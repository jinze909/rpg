using UnityEngine;

namespace Rpg.Soundwell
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
    /// </summary>
    public sealed class RpgHeroWalkCycle
    {
        public const string TexturePath = "World/Characters/hero_walk";
        public const string DataPath = "World/Characters/hero_walk_atlas";
        public const float FramesPerSecond = 8f;

        // Shared for the whole session: the sheet is small and every walker
        // shows the same hero. The sprites live as long as the domain.
        private static RpgStageAtlas sharedAtlas;

        private readonly Sprite authoredSideIdle;

        public RpgHeroFacing Facing { get; private set; } = RpgHeroFacing.Side;
        public bool FacingLeft { get; private set; }
        public bool IsMoving { get; private set; }
        private bool hasMoved;

        /// <summary>True when the generated walk sheet loaded.</summary>
        public bool HasSheet => Atlas() != null;

        /// <summary>The horizontal scale a stage Image needs for the current facing.</summary>
        public float ScaleX => Facing == RpgHeroFacing.Side && FacingLeft ? -1f : 1f;

        public RpgHeroWalkCycle(Sprite authoredSideIdle)
        {
            this.authoredSideIdle = authoredSideIdle;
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
            return Current(time);
        }

        /// <summary>The sprite for the current facing and motion.</summary>
        public Sprite Current(float time)
        {
            RpgStageAtlas atlas = Atlas();
            string prefix = Facing == RpgHeroFacing.Down ? "hero_down"
                : Facing == RpgHeroFacing.Up ? "hero_up" : "hero_side";
            if (!IsMoving)
            {
                if (!hasMoved && authoredSideIdle != null)
                    return authoredSideIdle;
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
