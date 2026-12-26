using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// SCENE_SCRIPT_M13 二: once the player checks the six preparations, Qi
    /// Que's table reads them out one by one, each as the earlier choices left
    /// it. They are read once, save nothing and lock nothing.
    /// </summary>
    public sealed class M13PreparationTableTests
    {
        private static readonly string[] Ordinals =
            { "第一项，", "第二项，", "第三项，", "第四项，", "第五项，", "第六项，" };

        [Test]
        public void TheStandardPathReadsTheScriptsOwnSixItems()
        {
            string script = System.IO.File.ReadAllText(System.IO.Path.Combine(
                System.IO.Directory.GetCurrentDirectory(), "docs", "narrative", "SCENE_SCRIPT_M13.md"));
            foreach (string key in new M13PreparationTable(true, true, true, true, true, true).LineKeys)
                Assert.That(script, Does.Contain(RpgUiLocalization.Get(key, RpgUiLocalization.Chinese)), key);
        }

        [Test]
        public void EachItemFollowsItsOwnFact()
        {
            Assert.That(Keys(false, true, true, true, true, true), Is.EqualTo(Swapped(
                (1, M13PreparationTable.BerthsHanOutKey), (5, M13PreparationTable.AlliesHanOutKey))));
            Assert.That(Keys(true, false, true, true, true, true), Is.EqualTo(Swapped(
                (5, M13PreparationTable.AlliesYiLeiAwayKey))));
            Assert.That(Keys(false, false, true, true, true, true), Is.EqualTo(Swapped(
                (1, M13PreparationTable.BerthsHanOutKey), (5, M13PreparationTable.AlliesNeitherKey))));
            Assert.That(Keys(true, true, false, true, true, true), Is.EqualTo(Swapped(
                (4, M13PreparationTable.SupplyGapKey))));
            Assert.That(Keys(true, true, true, false, true, true), Is.EqualTo(Swapped(
                (3, M13PreparationTable.PeopleRuiyaWaitingKey))));
            Assert.That(Keys(true, true, true, true, false, true), Is.EqualTo(Swapped(
                (2, M13PreparationTable.ContactsNoneKey))));
            Assert.That(Keys(true, true, true, true, true, false), Is.EqualTo(Swapped(
                (6, M13PreparationTable.AccountOpenKey))));
        }

        [Test]
        public void TheSavedChoicesDecideTheItems()
        {
            Dictionary<string, int> facts = Seed(M10HanLedgerUse.KeepConfidential);
            Func<string, int> read = Reader(facts);
            var before = new Dictionary<string, int>(facts);
            M13PreparationTable? kept = M13PreparationTable.Read(read);
            Assert.That(kept.HasValue, Is.True);
            Assert.That(kept.Value.HanQiaoInOffice, Is.True);
            Assert.That(kept.Value.YiLeiWithAuthority, Is.True);
            Assert.That(kept.Value.SupplyFullySigned, Is.True);
            Assert.That(facts, Is.EquivalentTo(before));

            M13PreparationTable? published = M13PreparationTable.Read(Reader(Seed(M10HanLedgerUse.PublishDraft)));
            Assert.That(published.HasValue, Is.True);
            Assert.That(published.Value.HanQiaoInOffice, Is.False, "Publishing the report cost Han Qiao his post.");

            facts[M12BridgeTruthFacts.ConfirmedKey] = 0;
            Assert.That(M13PreparationTable.Read(read), Is.Null, "Without the bell-tower record nothing is guessed.");
            Assert.That(M13PreparationTable.Read(null), Is.Null);
        }

        [Test]
        public void CheckingReadsTheSixOnceAndEveryPageFits()
        {
            foreach (string language in new[] { RpgUiLocalization.Chinese, RpgUiLocalization.English })
                foreach (float aspect in new[] { 16f / 9f, 320f / 800f, 320f / 568f })
                    AssertReadOnce(language, aspect);
        }

        private static void AssertReadOnce(string language, float aspect)
        {
            string label = $"{language} {aspect}";
            var root = new GameObject("M13 six preparations");
            string previous = RpgUiLocalization.Language;
            M13DepartureRiskView view = null;
            try
            {
                RpgUiLocalization.SetLanguage(language);
                // The longest wording of every item.
                var table = new M13PreparationTable(false, false, false, false, false, false);
                var session = new M13DepartureRiskSession();
                view = new M13DepartureRiskView(root.transform, session, _ => { },
                    onPreparationVerificationRequested: () => session.TryConfirmSafetyPreparation(true),
                    preparations: table);
                view.LayoutForViewportAspect(aspect);
                string[] items = table.LineKeys.Select(key => RpgUiLocalization.Get(key)).ToArray();
                Assert.That(view.Pager.FullText, Does.Not.Contain(items[1]), label + ": not before the check.");

                view.Pager.FinishAll();
                view.CompletePrepButton.onClick.Invoke();
                Assert.That(session.SafetyPreparationComplete, Is.True, label);
                string full = view.Pager.FullText;
                int last = -1;
                foreach (string item in items)
                {
                    int index = full.IndexOf(item, StringComparison.Ordinal);
                    Assert.That(index, Is.GreaterThan(last), label + ": " + item);
                    last = index;
                }
                string prepared = RpgUiLocalization.Get("m13.departure_risk.risk.prepared");
                Assert.That(full.IndexOf(prepared, StringComparison.Ordinal), Is.GreaterThan(last), label);

                bool portrait = aspect < 1f;
                Canvas canvas = view.Panel.GetComponentInParent<Canvas>();
                string suffix = language == RpgUiLocalization.Chinese ? "zh" : "en";
                for (int page = 0; page < 60; page++)
                {
                    view.Pager.RevealPage();
                    Canvas.ForceUpdateCanvases();
                    Assert.That(view.Pager.PageText.preferredHeight,
                        Is.LessThanOrEqualTo(view.Pager.PageText.rectTransform.rect.height + 1f),
                        label + " page " + page);
                    if (page == 1)
                        RpgFrameCapture.CaptureOverlayCanvasAt(canvas,
                            $"m13-six-preparations-{suffix}-" + (!portrait ? "960x540"
                                : aspect < 0.5f ? "320x800" : "320x568"),
                            portrait ? 320 : 960, !portrait ? 540 : aspect < 0.5f ? 800 : 568);
                    if (!view.Pager.HasMorePages)
                        break;
                    view.Pager.NextButton.onClick.Invoke();
                }
                Assert.That(view.Pager.HasMorePages, Is.False, label);
                Assert.That(view.RouteCButton.IsInteractable(), Is.True, label + ": no item locks a route.");

                view.AgreeThreeBellsButton.onClick.Invoke();
                Assert.That(view.Pager.FullText, Does.Not.Contain(items[1]), label + ": read once.");
                Assert.That(view.Pager.FullText, Does.Contain(prepared), label);
            }
            finally
            {
                view?.Dispose();
                RpgUiLocalization.SetLanguage(previous);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static string[] Keys(bool han, bool yiLei, bool supply, bool ruiya, bool cases, bool registered)
        {
            string[] keys = new M13PreparationTable(han, yiLei, supply, ruiya, cases, registered).LineKeys.ToArray();
            for (int i = 0; i < Ordinals.Length; i++)
                Assert.That(RpgUiLocalization.Get(keys[i + 1], RpgUiLocalization.Chinese),
                    Does.StartWith(Ordinals[i]), keys[i + 1]);
            return keys;
        }

        private static string[] Swapped(params (int Index, string Key)[] changes)
        {
            string[] keys =
            {
                M13PreparationTable.IntroKey, M13PreparationTable.BerthsKey, M13PreparationTable.ContactsKey,
                M13PreparationTable.PeopleKey, M13PreparationTable.SupplyKey, M13PreparationTable.AlliesKey,
                M13PreparationTable.AccountKey, M13PreparationTable.ClosingKey
            };
            foreach (var (index, key) in changes)
                keys[index] = key;
            return keys;
        }

        internal static Dictionary<string, int> Seed(M10HanLedgerUse ledger)
        {
            var facts = new Dictionary<string, int>();
            Func<string, int> read = Reader(facts);
            Action<string, int> write = (key, value) => facts[key] = value;
            ReturnFinaleFlowHostTests.SeedThroughM09(facts);
            ReturnFinaleFlowHostTests.WriteM03Camp(write, M03LuConfession.NotAsked, M03SecrecyAnswer.NotTriggered);
            ReturnFinaleFlowHostTests.RecordM10AndM11(read, write, true, ledger);
            Assert.That(M12BridgeTruthFacts.TryRecord(new M12BridgeTruthRecord(
                false, false, M12LuConfrontationReply.YouTookTheirRoad, true, M12StatementFlags.AllWithShenLi,
                false, ledger == M10HanLedgerUse.PublishDraft, M12TruthDisclosure.WillingKnowersLedger,
                M12JiangShenPresence.InPerson, true), read, write), Is.True);
            return facts;
        }

        private static Func<string, int> Reader(Dictionary<string, int> values) =>
            key => values.TryGetValue(key, out int value) ? value : 0;
    }
}
