// Velocity Vault - ZeroFlux Games
// Input wrapper that works with the legacy Input Manager, the new Input System, or both.
using UnityEngine;
#if VV_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ZeroFlux.VelocityVault
{
    public enum VVKey { W, A, S, D, Up, Down, Left, Right, Space, LeftShift, Q, E, C, N, H, R, Alpha1, Alpha2, Alpha3, Alpha4, Alpha5, Alpha6 }

    public static class VV_Input
    {
#if VV_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        static Key Map(VVKey k)
        {
            switch (k)
            {
                case VVKey.W: return Key.W;
                case VVKey.A: return Key.A;
                case VVKey.S: return Key.S;
                case VVKey.D: return Key.D;
                case VVKey.Up: return Key.UpArrow;
                case VVKey.Down: return Key.DownArrow;
                case VVKey.Left: return Key.LeftArrow;
                case VVKey.Right: return Key.RightArrow;
                case VVKey.Space: return Key.Space;
                case VVKey.LeftShift: return Key.LeftShift;
                case VVKey.Q: return Key.Q;
                case VVKey.E: return Key.E;
                case VVKey.C: return Key.C;
                case VVKey.N: return Key.N;
                case VVKey.H: return Key.H;
                case VVKey.R: return Key.R;
                case VVKey.Alpha1: return Key.Digit1;
                case VVKey.Alpha2: return Key.Digit2;
                case VVKey.Alpha3: return Key.Digit3;
                case VVKey.Alpha4: return Key.Digit4;
                case VVKey.Alpha5: return Key.Digit5;
                default: return Key.Digit6;
            }
        }

        public static bool Held(VVKey k) { var kb = Keyboard.current; return kb != null && kb[Map(k)].isPressed; }
        public static bool Down(VVKey k) { var kb = Keyboard.current; return kb != null && kb[Map(k)].wasPressedThisFrame; }
        public static bool MouseHeld(int b)
        {
            var m = Mouse.current; if (m == null) return false;
            return b == 0 ? m.leftButton.isPressed : b == 1 ? m.rightButton.isPressed : m.middleButton.isPressed;
        }
        public static Vector2 MouseDelta() { var m = Mouse.current; return m == null ? Vector2.zero : m.delta.ReadValue() * 0.1f; }
        public static float Scroll() { var m = Mouse.current; return m == null ? 0f : m.scroll.ReadValue().y / 120f; }
#elif ENABLE_LEGACY_INPUT_MANAGER
        static KeyCode Map(VVKey k)
        {
            switch (k)
            {
                case VVKey.W: return KeyCode.W;
                case VVKey.A: return KeyCode.A;
                case VVKey.S: return KeyCode.S;
                case VVKey.D: return KeyCode.D;
                case VVKey.Up: return KeyCode.UpArrow;
                case VVKey.Down: return KeyCode.DownArrow;
                case VVKey.Left: return KeyCode.LeftArrow;
                case VVKey.Right: return KeyCode.RightArrow;
                case VVKey.Space: return KeyCode.Space;
                case VVKey.LeftShift: return KeyCode.LeftShift;
                case VVKey.Q: return KeyCode.Q;
                case VVKey.E: return KeyCode.E;
                case VVKey.C: return KeyCode.C;
                case VVKey.N: return KeyCode.N;
                case VVKey.H: return KeyCode.H;
                case VVKey.R: return KeyCode.R;
                case VVKey.Alpha1: return KeyCode.Alpha1;
                case VVKey.Alpha2: return KeyCode.Alpha2;
                case VVKey.Alpha3: return KeyCode.Alpha3;
                case VVKey.Alpha4: return KeyCode.Alpha4;
                case VVKey.Alpha5: return KeyCode.Alpha5;
                default: return KeyCode.Alpha6;
            }
        }

        public static bool Held(VVKey k) { return Input.GetKey(Map(k)); }
        public static bool Down(VVKey k) { return Input.GetKeyDown(Map(k)); }
        public static bool MouseHeld(int b) { return Input.GetMouseButton(b); }
        public static Vector2 MouseDelta() { return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")); }
        public static float Scroll() { return Input.mouseScrollDelta.y; }
#else
        public static bool Held(VVKey k) { return false; }
        public static bool Down(VVKey k) { return false; }
        public static bool MouseHeld(int b) { return false; }
        public static Vector2 MouseDelta() { return Vector2.zero; }
        public static float Scroll() { return 0f; }
#endif

        public static float Axis(VVKey neg, VVKey pos, VVKey neg2, VVKey pos2)
        {
            float v = 0f;
            if (Held(pos) || Held(pos2)) v += 1f;
            if (Held(neg) || Held(neg2)) v -= 1f;
            return v;
        }
    }
}
