using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    public sealed class WhitewaterDefenseMultiAspectFocusTests
    {
        private static readonly float[] SupportedAspects =
        {
            16f / 9f,
            4f / 3f,
            21f / 9f,
            32f / 9f,
            9f / 16f,
        };

        [Test]
        public void S00MultiAspectVerticalNavigationReachesEveryActiveActionAcrossBattleStates()
        {
            var root = new GameObject("S00 multi-aspect focus probe");
            try
            {
                var defence = root.AddComponent<WhitewaterDefenseEncounter>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                MethodInfo build = typeof(WhitewaterDefenseEncounter).GetMethod("BuildHud", flags);
                MethodInfo layout = typeof(WhitewaterDefenseEncounter).GetMethod("LayoutForViewportAspect", flags);
                Assert.That(build, Is.Not.Null);
                Assert.That(layout, Is.Not.Null);

                build.Invoke(defence, null);
                Canvas hud = root.GetComponentsInChildren<Canvas>(true)
                    .Single(canvas => canvas.name == "S00 ORK bridgehead defence HUD");

                Button FindButton(string name)
                {
                    Transform found = hud.transform.Find(name);
                    Assert.That(found, Is.Not.Null, name);
                    Button button = found.GetComponent<Button>();
                    Assert.That(button, Is.Not.Null, name);
                    return button;
                }

                Button attack = FindButton("S00 ORK attack");
                Button shield = FindButton("S00 ORK shield");
                Button steady = FindButton("S00 ORK steady");
                Button retry = FindButton("S00 ORK retry");
                Button cont = FindButton("S00 ORK continue");
                Button retreat = FindButton("S00 ORK retreat");
                Button[] allCommands = { attack, shield, steady, retry, cont, retreat };
                Button[] enemyCards =
                {
                    FindButton("S00 enemy card 0"),
                    FindButton("S00 enemy card 1"),
                    FindButton("S00 enemy card 2"),
                };
                RectTransform commandBar = (RectTransform)hud.transform.Find("S00 battle command bar");
                Assert.That(commandBar, Is.Not.Null);

                foreach (Button command in allCommands)
                {
                    Assert.That(command.navigation.mode, Is.EqualTo(Navigation.Mode.Vertical),
                        command.name + " must use Vertical navigation so Left/Right stays free for target cycling.");
                }

                foreach (Button card in enemyCards)
                {
                    card.gameObject.SetActive(true);
                    Assert.That(card.navigation.mode, Is.EqualTo(Navigation.Mode.None),
                        card.name + " must not become a gamepad focus stop.");
                }

                void SetActiveColumn(params Button[] activeButtons)
                {
                    foreach (Button button in allCommands)
                    {
                        bool active = activeButtons.Contains(button);
                        button.gameObject.SetActive(active);
                        button.interactable = active;
                    }
                }

                // Portrait screens draw the HUD uiScale times as big.
                Rect Box(RectTransform rect)
                {
                    Vector2 size = Vector2.Scale(rect.sizeDelta, rect.localScale);
                    return new Rect(rect.anchoredPosition - size * 0.5f, size);
                }

                void VerifyColumn(float aspect, string stateName, params Button[] expectedOrder)
                {
                    SetActiveColumn(expectedOrder);
                    layout.Invoke(defence, new object[] { aspect });
                    Canvas.ForceUpdateCanvases();

                    Rect panelBox = Box(commandBar);
                    for (int i = 0; i < expectedOrder.Length; i++)
                    {
                        Button current = expectedOrder[i];
                        string context = $"{stateName} at aspect {aspect:0.00} ({current.name})";

                        Assert.That(current.FindSelectableOnLeft(), Is.Null,
                            "Left navigation must stay free for target cycling: " + context);
                        Assert.That(current.FindSelectableOnRight(), Is.Null,
                            "Right navigation must stay free for target cycling: " + context);

                        Selectable expectedUp = i > 0 ? expectedOrder[i - 1] : null;
                        Selectable expectedDown = i + 1 < expectedOrder.Length ? expectedOrder[i + 1] : null;
                        Assert.That(current.FindSelectableOnUp(), Is.SameAs(expectedUp),
                            "Up navigation mismatch: " + context);
                        Assert.That(current.FindSelectableOnDown(), Is.SameAs(expectedDown),
                            "Down navigation mismatch: " + context);

                        Rect currentBox = Box((RectTransform)current.transform);
                        Assert.That(
                            currentBox.xMin >= panelBox.xMin - 0.5f &&
                            currentBox.xMax <= panelBox.xMax + 0.5f &&
                            currentBox.yMin >= panelBox.yMin - 0.5f &&
                            currentBox.yMax <= panelBox.yMax + 0.5f,
                            Is.True,
                            $"Active button must stay inside command bar: {context} ({currentBox} in {panelBox}).");

                        if (i > 0)
                        {
                            Rect aboveBox = Box((RectTransform)expectedOrder[i - 1].transform);
                            Assert.That(aboveBox.yMin, Is.GreaterThanOrEqualTo(currentBox.yMax - 0.5f),
                                $"Buttons must stack top-to-bottom without overlap: {context} ({aboveBox} over {currentBox}).");
                        }
                    }
                }

                foreach (float aspect in SupportedAspects)
                {
                    VerifyColumn(aspect, "T1 (Attack + Leave)", attack, retreat);
                    VerifyColumn(aspect, "T2 (Attack + Shield + Leave)", attack, shield, retreat);
                    VerifyColumn(aspect, "T4 (Attack + Shield + Steady + Leave)", attack, shield, steady, retreat);
                    VerifyColumn(aspect, "Failure (Retry + Leave)", retry, retreat);
                    VerifyColumn(aspect, "Victory (Continue only)", cont);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void S00MultiAspectAttackButtonRetainsHorizontalCycleHandlerAcrossResizes()
        {
            var root = new GameObject("S00 multi-aspect cycle probe");
            try
            {
                var defence = root.AddComponent<WhitewaterDefenseEncounter>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                MethodInfo build = typeof(WhitewaterDefenseEncounter).GetMethod("BuildHud", flags);
                MethodInfo layout = typeof(WhitewaterDefenseEncounter).GetMethod("LayoutForViewportAspect", flags);
                Assert.That(build, Is.Not.Null);
                Assert.That(layout, Is.Not.Null);

                build.Invoke(defence, null);
                Canvas hud = root.GetComponentsInChildren<Canvas>(true)
                    .Single(canvas => canvas.name == "S00 ORK bridgehead defence HUD");
                Transform attackTransform = hud.transform.Find("S00 ORK attack");
                Assert.That(attackTransform, Is.Not.Null);
                Type cycleHandlerType = typeof(WhitewaterDefenseEncounter).Assembly
                    .GetType("Rpg.Runtime.RpgHorizontalCycleHandler");
                Assert.That(cycleHandlerType, Is.Not.Null,
                    "RpgHorizontalCycleHandler type must exist in Rpg.Runtime.");
                var cycleHandler = attackTransform.GetComponent(cycleHandlerType) as Behaviour;
                Assert.That(cycleHandler, Is.Not.Null,
                    "Attack button must carry RpgHorizontalCycleHandler for gamepad Left/Right target cycling.");

                foreach (float aspect in SupportedAspects)
                {
                    layout.Invoke(defence, new object[] { aspect });
                    Assert.That(cycleHandler.enabled, Is.True,
                        $"Horizontal target-cycle handler must remain enabled at aspect {aspect:0.00}.");
                    Assert.That(attackTransform.GetComponent<Button>().navigation.mode,
                        Is.EqualTo(Navigation.Mode.Vertical),
                        $"Attack navigation must remain Vertical at aspect {aspect:0.00}.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
