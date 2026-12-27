using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace Rpg.Tests.Editor
{
    /// <summary>
    /// Damage numbers in the story skirmishes: two on one fighter at once
    /// (a strike and a hit, or this round over the last) used to print on
    /// top of each other in the M07 cargo-inspection frames (FUN-001).
    /// </summary>
    public sealed class RpgSkirmishFeedbackTests
    {
        [Test]
        public void NumbersOnOneFighterStackInsteadOfOverlapping()
        {
            var root = new GameObject("Skirmish feedback", typeof(RectTransform));
            try
            {
                var feedback = root.AddComponent<RpgSkirmishFeedback>();
                var parent = (RectTransform)root.transform;
                const int size = 18;
                Text first = feedback.Pop(parent, new Vector2(100f, 40f), 20f, "-4", Color.white, size, null);
                Text second = feedback.Pop(parent, new Vector2(100f, 40f), 20f, "-3", Color.white, size, null);
                Text third = feedback.Pop(parent, new Vector2(104f, 40f), 20f, "-2", Color.white, size, null);
                Text elsewhere = feedback.Pop(parent, new Vector2(300f, 40f), 20f, "-1", Color.white, size, null);

                float line = size * RpgSkirmishFeedback.StackLines;
                Assert.That(first.rectTransform.anchoredPosition.y, Is.EqualTo(40f).Within(0.01f));
                Assert.That(second.rectTransform.anchoredPosition.y, Is.EqualTo(40f + line).Within(0.01f));
                Assert.That(third.rectTransform.anchoredPosition.y, Is.EqualTo(40f + 2f * line).Within(0.01f),
                    "A number a few pixels off the same fighter still stacks.");
                Assert.That(elsewhere.rectTransform.anchoredPosition.y, Is.EqualTo(40f).Within(0.01f),
                    "Another fighter's number starts at its own place.");
                Assert.That(second.rectTransform.anchoredPosition.y - first.rectTransform.anchoredPosition.y,
                    Is.GreaterThanOrEqualTo(size), "The two lines do not overlap.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
