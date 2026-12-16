using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace PineappleMadhouse
{
    /// <summary>The options panel (audio for now), opened from the main menu or the in-game menu.</summary>
    public partial class Game1
    {
        static readonly string[] SliderNames = { "MASTER", "WEAPONS", "MOVEMENT", "HITS AND KILLS", "MENU CLICKS" };
        Settings settings;
        bool optionsOpen;
        int dragSlider = -1;

        ref float SliderValue(int i)
        {
            switch (i)
            {
                case 1: return ref settings.Weapons;
                case 2: return ref settings.Movement;
                case 3: return ref settings.Hits;
                case 4: return ref settings.Menu;
                default: return ref settings.Master;
            }
        }

        /// <summary>A sound of the slider's kind, so you hear the new volume when you let go.</summary>
        SoundEffect SliderSample(int i) => i == 1 ? sfx.Shot : i == 2 ? sfx.Jump : i == 3 ? sfx.Kill : i == 4 ? sfx.Click : sfx.Bonk;

        void OpenOptions() { optionsOpen = true; dragSlider = -1; }

        void CloseOptions() { optionsOpen = false; dragSlider = -1; SaveSettings(); }

        /// <summary>Remembers the name, address and volumes for next time.</summary>
        void SaveSettings()
        {
            if (demoPath != null || settings == null) return;
            settings.Name = NetX.CleanName(nameText);
            settings.Address = addrText.Trim();
            settings.Save();
        }

        void DrawOptions()
        {
            int u = UiScale, w = 260 * u, x = (VW - w) / 2, rows = SliderNames.Length;
            int ph = (78 + rows * 28) * u, y = (VH - ph) / 2;
            Fill(new Rectangle(0, 0, VW, VH), new Color(0, 0, 0, 120));
            Panel(new Rectangle(x - 16 * u, y, w + 32 * u, ph)); y += 12 * u;
            TextC("AUDIO", y, 2, new Color(255, 210, 0)); y += 26 * u;

            if (dragSlider >= 0 && ms.LeftButton == ButtonState.Released)
            {
                sfx.Play(SliderSample(dragSlider));
                dragSlider = -1;
            }
            for (int i = 0; i < rows; i++)
            {
                ref float v = ref SliderValue(i);
                Text(SliderNames[i], x, y, 1, new Color(60, 240, 255));
                string pct = (int)Math.Round(v * 100) + "%";
                Text(pct, x + w - TextW(pct, 1), y, 1, Color.White);
                var bar = new Rectangle(x, y + 11 * u, w, 9 * u);
                // The grab area is a bit taller than the bar so it's easy to hit.
                var grab = new Rectangle(bar.X - 4 * u, bar.Y - 4 * u, bar.Width + 8 * u, bar.Height + 8 * u);
                if (uiClick && grab.Contains(ms.Position)) dragSlider = i;
                if (dragSlider == i && ms.LeftButton == ButtonState.Pressed) v = MathHelper.Clamp((ms.X - bar.X) / (float)bar.Width, 0, 1);
                bool hot = dragSlider == i || grab.Contains(ms.Position);
                Fill(bar, new Color(25, 12, 50));
                Fill(new Rectangle(bar.X, bar.Y, (int)(bar.Width * v), bar.Height), hot ? new Color(255, 60, 200) : new Color(170, 50, 150));
                Fill(new Rectangle(bar.X + (int)((bar.Width - 4 * u) * v), bar.Y - 2 * u, 4 * u, bar.Height + 4 * u), Color.White);
                y += 28 * u;
            }
            y += 4 * u;
            if (Button(new Rectangle(x + w / 4, y, w / 2, 22 * u), "DONE")) pending = CloseOptions;
        }
    }
}
