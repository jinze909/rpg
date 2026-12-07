using NUnit.Framework;
using Rpg.Runtime;
using UnityEngine;

namespace Rpg.Tests.Editor
{
    public sealed class EchoWellLargeMapExplorationHostLifecycleTests
    {
        [Test]
        public void ExternalCanvasTeardownMarksDisposedAndFailsClosedSafely()
        {
            var root = new GameObject("EchoWell external teardown");
            EchoWellLargeMapExplorationHost host = null;
            try
            {
                host = new EchoWellLargeMapExplorationHost(root.transform);
                Assert.That(host.IsDisposed, Is.False);

                UnityEngine.Object.DestroyImmediate(root);
                root = null;

                Assert.That(host.IsDisposed, Is.True);
                Assert.That(host.Step(Vector2.right, 0.1f), Is.False);
                Assert.That(host.TryInteract(), Is.False);
                Assert.DoesNotThrow(() => host.LayoutForViewportAspect(16f / 9f));
                Assert.DoesNotThrow(() => host.RefreshHud());
                Assert.DoesNotThrow(() => host.Dispose());
            }
            finally
            {
                host?.Dispose();
                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void InvalidViewportAspectAndDisposedChildComponentsDoNotThrow()
        {
            var root = new GameObject("EchoWell child disposal and aspect");
            EchoWellLargeMapExplorationHost host = null;
            try
            {
                host = new EchoWellLargeMapExplorationHost(root.transform);

                Assert.DoesNotThrow(() => host.LayoutForViewportAspect(float.NaN));
                Assert.DoesNotThrow(() => host.LayoutForViewportAspect(float.PositiveInfinity));
                Assert.DoesNotThrow(() => host.LayoutForViewportAspect(0f));
                Assert.DoesNotThrow(() => host.LayoutForViewportAspect(-1f));

                host.HeroVisual.Dispose();
                host.BeastVisual.Dispose();
                host.MinimapHud.Dispose();
                host.LockBreakHud.Dispose();

                Assert.DoesNotThrow(() => host.Step(Vector2.right, 0.1f));
                Assert.DoesNotThrow(() => host.TryInteract());
                Assert.DoesNotThrow(() => host.LayoutForViewportAspect(16f / 9f));
                Assert.DoesNotThrow(() => host.RefreshHud());
            }
            finally
            {
                host?.Dispose();
                if (root != null)
                    UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
