using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class RpgChapterTitleCardLocaleTests
    {
        [Test]
        public void ActiveChapterCardFollowsLiveLocaleAcrossAllChaptersAndUnsubscribesOnCleanup()
        {
            string previousLanguage = RpgUiLocalization.Language;
            var host = new GameObject("ChapterTitleCardLocaleTestHost");
            RpgChapterTitleCardDirector director = null;
            try
            {
                director = host.AddComponent<RpgChapterTitleCardDirector>();

                // PrologueReturnTide: live ZH <-> EN switch without calling StepCard.
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                director.ShowChapterCard(ChapterTitleCardKind.PrologueReturnTide);
                Assert.That(director.IsCardVisible, Is.True);
                Assert.That(director.ActLabelText, Is.EqualTo("序章"));
                Assert.That(director.TitleLabelText, Is.EqualTo("归潮"));

                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.IsCardVisible, Is.True);
                Assert.That(director.ActLabelText, Is.EqualTo("PROLOGUE"));
                Assert.That(director.TitleLabelText, Is.EqualTo("The Return Tide"));

                // LinchaoHarbor
                director.ShowChapterCard(ChapterTitleCardKind.LinchaoHarbor);
                Assert.That(director.ActLabelText, Is.EqualTo("ACT I"));
                Assert.That(director.TitleLabelText, Is.EqualTo("Linchao Harbor"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.ActLabelText, Is.EqualTo("序幕"));
                Assert.That(director.TitleLabelText, Is.EqualTo("临潮渡口"));

                // BellridgeEchoWell
                director.ShowChapterCard(ChapterTitleCardKind.BellridgeEchoWell);
                Assert.That(director.ActLabelText, Is.EqualTo("第一章"));
                Assert.That(director.TitleLabelText, Is.EqualTo("钟岭声井"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.ActLabelText, Is.EqualTo("CHAPTER I"));
                Assert.That(director.TitleLabelText, Is.EqualTo("Bellridge Echo Well"));

                // BrokenBridgeArchive
                director.ShowChapterCard(ChapterTitleCardKind.BrokenBridgeArchive);
                Assert.That(director.ActLabelText, Is.EqualTo("CHAPTER II"));
                Assert.That(director.TitleLabelText, Is.EqualTo("Broken Bridge Archive"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.ActLabelText, Is.EqualTo("第二章"));
                Assert.That(director.TitleLabelText, Is.EqualTo("断桥旧档"));

                // SouthernMineCamp
                director.ShowChapterCard(ChapterTitleCardKind.SouthernMineCamp);
                Assert.That(director.ActLabelText, Is.EqualTo("第六章"));
                Assert.That(director.TitleLabelText, Is.EqualTo("山南矿营"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.ActLabelText, Is.EqualTo("CHAPTER VI"));
                Assert.That(director.TitleLabelText, Is.EqualTo("Southern Mine Camp"));

                // Custom act label is preserved while default title updates live.
                director.ShowChapterCard(ChapterTitleCardKind.LinchaoHarbor, customActLabel: "INTERLUDE");
                Assert.That(director.ActLabelText, Is.EqualTo("INTERLUDE"));
                Assert.That(director.TitleLabelText, Is.EqualTo("Linchao Harbor"));
                RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese);
                Assert.That(director.ActLabelText, Is.EqualTo("INTERLUDE"));
                Assert.That(director.TitleLabelText, Is.EqualTo("临潮渡口"));

                // Dismissed card stays hidden across locale changes.
                director.DismissCard();
                Assert.That(director.IsCardVisible, Is.False);
                RpgUiLocalization.SetLanguage(RpgUiLocalization.English);
                Assert.That(director.IsCardVisible, Is.False);

                // Cleanup unsubscribes safely.
                director.ShowChapterCard(ChapterTitleCardKind.PrologueReturnTide);
                director.CleanupVisuals();
                Assert.That(director.IsCardVisible, Is.False);
                Assert.That(director.CardCanvas, Is.Null);
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.Chinese));
                Assert.DoesNotThrow(() => RpgUiLocalization.SetLanguage(RpgUiLocalization.English));
            }
            finally
            {
                if (director != null)
                {
                    director.CleanupVisuals();
                }

                RpgUiLocalization.SetLanguage(previousLanguage);
                Object.DestroyImmediate(host);
            }
        }
    }
}
