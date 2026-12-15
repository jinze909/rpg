using UnityEngine;

namespace Rpg.Runtime
{
    public readonly struct RpgControlFrame
    {
        public Vector2 Movement { get; }
        public bool Ring { get; }
        public bool Wrap { get; }
        public bool Retry { get; }
        public bool Back { get; }
        public bool Carry { get; }
        public bool Gate { get; }

        private RpgControlFrame(Vector2 movement, bool ring, bool wrap,
            bool retry, bool back, bool carry, bool gate)
        {
            Movement = Vector2.ClampMagnitude(movement, 1f);
            Ring = ring;
            Wrap = wrap;
            Retry = retry;
            Back = back;
            Carry = carry;
            Gate = gate;
        }

        public static bool EnterRequested(bool keyboardF2, bool gamepadSouth) =>
            keyboardF2 || gamepadSouth;

        // Pure mapping for independent, hardware-free Play Mode assertions.
        public static RpgControlFrame FromActions(Vector2 movement, bool ring, bool wrap,
            bool retry, bool back, bool carry, bool gate) =>
            new RpgControlFrame(movement, ring, wrap, retry, back, carry, gate);

        // Pure mapping helper retained for hardware-free regression assertions.
        public static RpgControlFrame FromButtons(Vector2 movement,
            bool keyboardRing, bool keyboardWrap, bool keyboardRetry, bool keyboardBack,
            bool gamepadSouth, bool gamepadEast, bool gamepadWest, bool gamepadNorth,
            bool keyboardCarry = false, bool gamepadLeftShoulder = false,
            bool keyboardGate = false, bool gamepadRightShoulder = false) =>
            FromActions(movement, keyboardRing || gamepadSouth, keyboardWrap || gamepadWest,
                keyboardRetry || gamepadNorth, keyboardBack || gamepadEast,
                keyboardCarry || gamepadLeftShoulder, keyboardGate || gamepadRightShoulder);
    }
}
