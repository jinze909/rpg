using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgTimeOfDayDialLocaleTests
    {
        [Test]
        public void TimeOfDayDialFollowsLiveLocaleAcrossAllPhasesPortraitHiddenAndCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("TimeOfDayDialLocaleTestHost");
            RpgTimeOfDayDialDirector director = null;
            try
            {
                director = host.AddComponent<RpgTimeOfDayDialDirector>();

                // Dawn (06:00) on portrait viewport 260px -> width 98.8f
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.ShowTime(360f, 260f);
                Assert.That(director.IsDialVisible, Is.True);
                Assert.That(director.DialRect.sizeDelta.x, Is.EqualTo(98.8f).Within(0.01f));
                Assert.That(director.PhaseLabelText, Is.EqualTo("拂晓"));
                Assert.That(director.ClockLabelText, Is.EqualTo("06:00"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.PhaseLabelText, Is.EqualTo("DAWN"));
                Assert.That(director.ClockLabelText, Is.EqualTo("06:00"));
                Assert.That(director.DialRect.sizeDelta.x, Is.EqualTo(98.8f).Within(0.01f));

                // Day (12:00) on narrow 220px -> clamped to 88f
                director.ShowTime(720f, 220f);
                Assert.That(director.PhaseLabelText, Is.EqualTo("DAY"));
                Assert.That(director.ClockLabelText, Is.EqualTo("12:00"));
                Assert.That(director.DialRect.sizeDelta.x, Is.EqualTo(88f).Within(0.01f));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.PhaseLabelText, Is.EqualTo("白昼"));
                Assert.That(director.ClockLabelText, Is.EqualTo("12:00"));
                Assert.That(director.DialRect.sizeDelta.x, Is.EqualTo(88f).Within(0.01f));

                // Dusk (18:30)
                director.ShowTime(1110f, 320f);
                Assert.That(director.PhaseLabelText, Is.EqualTo("薄暮"));
                Assert.That(director.ClockLabelText, Is.EqualTo("18:30"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.PhaseLabelText, Is.EqualTo("DUSK"));
                Assert.That(director.ClockLabelText, Is.EqualTo("18:30"));

                // Night (23:15)
                director.ShowTime(1395f, 320f);
                Assert.That(director.PhaseLabelText, Is.EqualTo("NIGHT"));
                Assert.That(director.ClockLabelText, Is.EqualTo("23:15"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.PhaseLabelText, Is.EqualTo("三更"));
                Assert.That(director.ClockLabelText, Is.EqualTo("23:15"));

                // Hidden state stays hidden across live locale toggle.
                director.HideDial();
                Assert.That(director.IsDialVisible, Is.False);
                Assert.That(director.DialCanvas.gameObject.activeSelf, Is.False);

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.IsDialVisible, Is.False);
                Assert.That(director.DialCanvas.gameObject.activeSelf, Is.False);

                // Cleanup unsubscribes safely; re-showing re-subscribes cleanly.
                director.CleanupVisuals();
                Assert.That(director.DialCanvas, Is.Null);
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.That(director.DialCanvas, Is.Null);

                director.ShowTime(360f, 260f);
                Assert.That(director.PhaseLabelText, Is.EqualTo("拂晓"));
                Assert.That(director.DialRect.sizeDelta.x, Is.EqualTo(98.8f).Within(0.01f));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.PhaseLabelText, Is.EqualTo("DAWN"));
                Assert.That(director.DialRect.sizeDelta.x, Is.EqualTo(98.8f).Within(0.01f));
            }
            finally
            {
                if (director != null)
                {
                    director.CleanupVisuals();
                }

                Object.DestroyImmediate(host);
                RpgUiLocalization.SetLanguage(previousLanguage);
            }
        }
    }
}
