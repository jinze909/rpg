using UnityEngine;

namespace Rpg.Runtime
{
    public enum RpgHeroFacing
    {
        Down,
        Up,
        Side
    }

    /// <summary>
    /// The ferry guide's four-direction walk: facing follows the last
    /// movement (down, up, or side with a left/right flip) and walking plays
    /// a four-frame cycle. Frames come from the generated
    /// World/Characters/hero_walk sheet. Until the hero first moves the
    /// authored ferry_guide_idle is shown, so scenes still open on the
    /// original art.
    /// The cycle owns presentation only; walkers keep their own position.
    ///
    /// M4: the frames are played by an Animator (hero_walk_animator: Facing
    /// int and Moving bool pick one of six clips) on a hidden SpriteRenderer;
    /// the cycle reads the animated sprite. Without the controller it falls
    /// back to picking frames from the sheet directly.
    /// </summary>
    public sealed class RpgHeroWalkCycle : System.IDisposable
    {
        public const string AnimatorPath = "World/Characters/hero_walk_animator";
        private static readonly int FacingParameter = Animator.StringToHash("Facing");
        private static readonly int MovingParameter = Animator.StringToHash("Moving");

        private readonly Transform animatorOwner;
        private GameObject animatorHost;
        private Animator animator;
        private SpriteRenderer animatedSprite;
        private RpgHeroPresentationJuice presentationJuice;
        private Vector2 lastMoveInput = Vector2.right;
        private bool animatorUnavailable;
        private float lastAnimatedTime = -1f;

        public const string TexturePath = "World/Characters/hero_walk";
        public const string DataPath = "World/Characters/hero_walk_atlas";
        public const float FramesPerSecond = 8f;

        // Shared for the whole session: the sheet is small and every walker
        // shows the same hero. The sprites live as long as the domain.
        private static RpgStageAtlas sharedAtlas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            sharedAtlas = null;
        }

        private readonly Sprite authoredSideIdle;

        public RpgHeroFacing Facing { get; private set; } = RpgHeroFacing.Side;
        public bool FacingLeft { get; private set; }
        public bool IsMoving { get; private set; }
        private bool hasMoved;

        /// <summary>True when the generated walk sheet loaded.</summary>
        public bool HasSheet => Atlas() != null;

        /// <summary>The horizontal scale a stage Image needs for the current facing.</summary>
        public float ScaleX => Facing == RpgHeroFacing.Side && FacingLeft ? -1f : 1f;

        /// <summary>True when the M4 Animator drives the frames.</summary>
        public bool UsesAnimator => EnsureAnimator();

        /// <summary>The Animator playing the walk (tests), or null.</summary>
        public Animator Animator => EnsureAnimator() ? animator : null;

        /// <param name="owner">Parent for the hidden animator host, so it goes away with the walker.</param>
        public RpgHeroWalkCycle(Sprite authoredSideIdle, Transform owner = null)
        {
            this.authoredSideIdle = authoredSideIdle;
            animatorOwner = owner;
            presentationJuice = RpgHeroPresentationJuice.EnsureAttached(owner);
        }

        public void Dispose()
        {
            if (presentationJuice != null)
            {
                presentationJuice.Cleanup();
                if (Application.isPlaying)
                    Object.Destroy(presentationJuice);
                else
                    Object.DestroyImmediate(presentationJuice);
                presentationJuice = null;
            }
            if (animatorHost != null)
            {
                if (Application.isPlaying)
                    Object.Destroy(animatorHost);
                else
                    Object.DestroyImmediate(animatorHost);
            }
            animatorHost = null;
            animator = null;
            animatedSprite = null;
        }

        /// <summary>
        /// Advance the facing from this frame's movement and return the
        /// sprite to show, or null when no art is available.
        /// </summary>
        public Sprite Step(Vector2 movement, float time) =>
            Step(movement, movement.sqrMagnitude > 1e-6f, time);

        /// <summary>
        /// Face the requested direction, but play the walk only when the
        /// walker actually moved (pushing into a wall just turns).
        /// </summary>
        public Sprite Step(Vector2 input, bool moved, float time)
        {
            if (input.sqrMagnitude > 1e-6f)
            {
                lastMoveInput = input;
                if (Mathf.Abs(input.x) > Mathf.Abs(input.y) * 1.1f)
                {
                    Facing = RpgHeroFacing.Side;
                    FacingLeft = input.x < 0f;
                }
                else
                    Facing = input.y > 0f ? RpgHeroFacing.Up : RpgHeroFacing.Down;
                hasMoved = true;
            }
            IsMoving = moved;
            presentationJuice?.Sample(Facing, FacingLeft, IsMoving, lastMoveInput, time);
            return Current(time);
        }

        /// <summary>The sprite for the current facing and motion.</summary>
        public Sprite Current(float time)
        {
            if (!IsMoving && !hasMoved && authoredSideIdle != null)
                return authoredSideIdle;
            Sprite animated = Animate(time);
            if (animated != null)
                return animated;
            RpgStageAtlas atlas = Atlas();
            string prefix = Facing == RpgHeroFacing.Down ? "hero_down"
                : Facing == RpgHeroFacing.Up ? "hero_up" : "hero_side";
            if (!IsMoving)
            {
                Sprite idle = atlas != null ? atlas.Get(prefix + "_idle") : null;
                return idle != null ? idle : authoredSideIdle;
            }
            var frames = atlas != null ? atlas.Group(prefix + "_walk") : null;
            if (frames == null || frames.Count == 0)
                return authoredSideIdle;
            int index = Mathf.FloorToInt(Mathf.Max(0f, time) * FramesPerSecond) % frames.Count;
            Sprite frame = frames[index];
            return frame != null ? frame : authoredSideIdle;
        }

        /// <summary>Face a direction without moving (e.g. toward a door).</summary>
        public void Face(RpgHeroFacing facing, bool left = false)
        {
            Facing = facing;
            FacingLeft = left;
            IsMoving = false;
            hasMoved = true;
        }

        private bool EnsureAnimator()
        {
            if (animator != null && animatedSprite != null)
                return true;
            if (animatorUnavailable)
                return false;
            var controller = Resources.Load<RuntimeAnimatorController>(AnimatorPath);
            if (controller == null)
            {
                animatorUnavailable = true;
                return false;
            }
            animatorHost = new GameObject("Hero walk animator");
            if (animatorOwner != null)
                animatorHost.transform.SetParent(animatorOwner, false);
            else
                animatorHost.hideFlags = HideFlags.HideAndDontSave;
            animatedSprite = animatorHost.AddComponent<SpriteRenderer>();
            // The stage Image (mirrored into the world) shows the frame;
            // this renderer only receives the animated sprite.
            animatedSprite.enabled = false;
            animator = animatorHost.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = controller;
            animator.Rebind();
            lastAnimatedTime = -1f;
            return true;
        }

        private Sprite Animate(float time)
        {
            if (!EnsureAnimator())
                return null;
            animator.SetInteger(FacingParameter,
                Facing == RpgHeroFacing.Down ? 0 : Facing == RpgHeroFacing.Up ? 1 : 2);
            animator.SetBool(MovingParameter, IsMoving);
            float elapsed = lastAnimatedTime < 0f ? 0f : Mathf.Max(0f, time - lastAnimatedTime);
            lastAnimatedTime = time;
            // In play mode an active Animator advances itself each frame;
            // Update(0) only applies a facing change now. Otherwise (edit
            // mode, inactive owner) the cycle advances it by the elapsed time.
            bool selfAdvancing = Application.isPlaying && animator.isActiveAndEnabled;
            animator.Update(selfAdvancing ? 0f : elapsed);
            return animatedSprite.sprite;
        }

        // Reload when the cached sprites were destroyed (e.g. by an unload
        // without a domain reload); a failed load is retried next time.
        private static RpgStageAtlas Atlas()
        {
            if (sharedAtlas != null && sharedAtlas.Texture != null &&
                sharedAtlas.Get("hero_down_idle") != null)
                return sharedAtlas;
            sharedAtlas = RpgStageAtlas.Load(TexturePath, DataPath);
            if (sharedAtlas != null && sharedAtlas.Get("hero_down_idle") == null)
                sharedAtlas = null;
            return sharedAtlas;
        }
    }
}
