using System.Collections;
using NUnit.Framework;
using Rpg.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// A scene that puts focus on a choice the pager is still holding back
    /// (M03's roll call put it on "keep listening" while five pages waited)
    /// must not leave Submit / Pad A pressing a hidden button: the pager takes
    /// focus back to its next control, and the choice gets it on the last page.
    /// </summary>
    public sealed class RpgDialoguePagerFocusTests
    {
        private static readonly string LongScene = string.Join("\n", new[]
        {
            "The roll book has a cloth-wrapped spine. Lu Jun does not look down.",
            "\"Third Brigade, First Battalion. Zhao Defu.\" Someone: \"Here.\"",
            "\"Qian Mancang.\" Nobody answers. He waits a beat.",
            "\"Sun Erlang.\" Nobody answers. The wind takes the lamp flame sideways.",
            "\"Li Shitou.\" Nobody answers. He closes the book on one finger.",
            "He reads the next name anyway, and the one after that.",
        });

        [UnityTest]
        public IEnumerator PagesWaitingTakeFocusBackFromAHiddenChoice()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode(expectDomainReload: true);
            yield return null;
            float speed = RpgDialoguePager.CharactersPerSecond;
            var root = new GameObject("pager focus test", typeof(RectTransform), typeof(Canvas));
            var events = new GameObject("events", typeof(EventSystem), typeof(InputSystemUIInputModule))
                .GetComponent<EventSystem>();
            try
            {
                RpgDialoguePager.CharactersPerSecond = 0f;
                var text = new GameObject("dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                    .GetComponent<Text>();
                text.transform.SetParent(root.transform, false);
                text.rectTransform.sizeDelta = new Vector2(420f, 90f);
                text.font = RpgUiLocalization.UiFontOr(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                text.fontSize = 17;
                text.text = LongScene;
                Button keepListening = RpgUiTheme.CreateButton(root.transform, "keep listening", Vector2.zero,
                    new Vector2(200f, 40f), 15, out _);
                RpgDialoguePager pager = RpgDialoguePager.Attach(text);
                pager.HoldChoices(keepListening);
                yield return null;
                Assert.That(pager.HasMorePages, Is.True);
                Assert.That(keepListening.IsInteractable(), Is.False, "Held back, the choice cannot be pressed.");

                // The scene moves focus onto its held choice, as M03 did.
                events.SetSelectedGameObject(keepListening.gameObject);
                yield return null;
                Assert.That(events.currentSelectedGameObject, Is.SameAs(pager.NextButton.gameObject),
                    "Pad A must read on, not press a hidden button.");
                Assert.That(pager.NextButton.navigation.mode, Is.EqualTo(Navigation.Mode.None),
                    "The stick a player walks with must not carry focus off the page arrow.");

                int guard = 0;
                while (pager.HasMorePages && guard++ < 20)
                {
                    events.SetSelectedGameObject(keepListening.gameObject);
                    yield return null;
                    Assert.That(events.currentSelectedGameObject, Is.SameAs(pager.NextButton.gameObject));
                    if (pager.PageCount - pager.PageIndex == 2)
                        break;
                    pager.NextButton.onClick.Invoke();
                    yield return null;
                }
                // The last turn, the way the player makes it: focus on the
                // page arrow when it goes away.
                Assert.That(events.currentSelectedGameObject, Is.SameAs(pager.NextButton.gameObject));
                pager.NextButton.onClick.Invoke();
                yield return null;
                yield return null;
                Assert.That(pager.HasMorePages, Is.False);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(keepListening.gameObject),
                    "Turning to the last page hands focus to the choice, so Pad A goes on.");
                events.SetSelectedGameObject(keepListening.gameObject);
                yield return null;
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.That(events.currentSelectedGameObject, Is.SameAs(keepListening.gameObject),
                    "On the last page the scene's own focus stands.");
                Assert.That(keepListening.IsInteractable(), Is.True);
            }
            finally
            {
                RpgDialoguePager.CharactersPerSecond = speed;
                Object.Destroy(root);
                Object.Destroy(events.gameObject);
            }
            yield return new ExitPlayMode();
        }
    }
}
