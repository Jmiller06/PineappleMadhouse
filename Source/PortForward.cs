using System;
using System.Threading;
using System.Threading.Tasks;
using Mono.Nat;

namespace PineappleMadhouse
{
    /// <summary>
    /// Asks the home router to send the game's port to this PC while a game is hosted (UPnP or
    /// NAT-PMP, through Mono.Nat), so friends can join over the internet without the host setting up
    /// port forwarding by hand. Not every router allows it; when none answers, the host is told to
    /// forward the port themselves. Everything here runs off the game thread and never throws into it.
    /// Same approach as Driftlanders' PortForward.
    /// </summary>
    public sealed class PortForward : IDisposable
    {
        public enum State { Searching, Open, Failed }

        readonly int port;
        readonly object gate = new object();
        readonly CancellationTokenSource giveUp = new CancellationTokenSource();
        INatDevice device;
        Mapping mapping;
        bool disposed;

        public State Current { get; private set; } = State.Searching;
        /// <summary>The address friends on the internet join with, once the router has told us.</summary>
        public string PublicAddress { get; private set; }
        /// <summary>One or two short lines for the host about how it went (Line2 may be null).</summary>
        public string Line1 { get; private set; }
        public string Line2 { get; private set; }

        /// <summary>How long to wait for a router to answer before giving up.</summary>
        public static readonly TimeSpan SearchTime = TimeSpan.FromSeconds(8);

        public PortForward(int port)
        {
            this.port = port;
            Line1 = "ASKING YOUR ROUTER TO OPEN THE PORT...";
            try
            {
                NatUtility.DeviceFound += OnDeviceFound;
                NatUtility.StartDiscovery();
            }
            catch (Exception e) { Fail(e.Message); return; }
            _ = Task.Delay(SearchTime, giveUp.Token).ContinueWith(t =>
            {
                if (t.IsCanceled) return;
                lock (gate) if (Current == State.Searching) Fail("no router answered");
            }, TaskScheduler.Default);
        }

        async void OnDeviceFound(object sender, DeviceEventArgs e)
        {
            lock (gate)
            {
                if (disposed || device != null) return;   // the first router that answers is the one
                device = e.Device;
            }
            try
            {
                var made = await e.Device.CreatePortMapAsync(new Mapping(Protocol.Udp, port, port, 0, "Pineapple Madhouse"));
                string address = null;
                try { address = (await e.Device.GetExternalIPAsync())?.ToString(); } catch (Exception) { }
                bool late;
                lock (gate)
                {
                    late = disposed;
                    if (!late)
                    {
                        mapping = made;
                        PublicAddress = address;
                        Current = State.Open;
                        Line1 = "ROUTER OPENED PORT " + port + " FOR YOU";
                        Line2 = address != null ? "INTERNET: JOIN WITH " + address : null;
                    }
                }
                if (late) { try { await e.Device.DeletePortMapAsync(made); } catch (Exception) { } }
                Console.WriteLine("[pineapple] UPnP: " + Line1 + " " + Line2);
            }
            catch (Exception ex)
            {
                lock (gate) { device = null; if (Current == State.Searching) Fail(ex.Message); }
            }
            finally { StopSearch(); }
        }

        void Fail(string why)
        {
            Current = State.Failed;
            Line1 = "ROUTER WOULD NOT OPEN PORT " + port;
            Line2 = "FOR INTERNET PLAY, FORWARD UDP " + port;
            Console.WriteLine("[pineapple] UPnP: could not open port " + port + " (" + why + ")");
            StopSearch();
        }

        void StopSearch()
        {
            try { giveUp.Cancel(); NatUtility.DeviceFound -= OnDeviceFound; NatUtility.StopDiscovery(); } catch (Exception) { }
        }

        /// <summary>Stops hosting: the router is asked to close the port again (waits a moment for it, no longer).</summary>
        public void Dispose()
        {
            INatDevice d; Mapping mp;
            lock (gate)
            {
                if (disposed) return;
                disposed = true;
                d = device; mp = mapping;
            }
            StopSearch();
            if (d != null && mp != null)
            {
                try { d.DeletePortMapAsync(mp).Wait(TimeSpan.FromSeconds(2)); } catch (Exception) { }
            }
        }
    }
}
