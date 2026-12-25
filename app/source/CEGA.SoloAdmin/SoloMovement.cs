using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Cega.SoloAdmin
{
    internal static class SoloMovement
    {
        internal static bool Enabled;
        internal static bool Available;
        internal static float Speed = 7f;
        internal static bool PanelOpen;
        private static PlayerControllerB safePlayer;
        private static SelectableLevel safeLevel;
        private static Vector3 safePosition;
        private static bool hasSafePosition;
        private static float nextSafeCheck;

        private static bool ClearAt(PlayerControllerB player, Vector3 position)
        {
            CharacterController controller = player.thisController;
            if (controller == null || !controller.enabled) return false;
            Transform t = controller.transform;
            Vector3 scale = t.lossyScale;
            float radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float halfLine = Mathf.Max(0f, controller.height * Mathf.Abs(scale.y) * .5f - radius);
            float insetRadius = Mathf.Max(.01f, radius - Mathf.Max(.03f, controller.skinWidth));
            Vector3 center = t.TransformPoint(controller.center) + position - t.position;
            Collider[] hits = Physics.OverlapCapsule(center + Vector3.up * halfLine, center - Vector3.up * halfLine,
                insetRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (Collider hit in hits)
            {
                if (hit == null || hit.transform.IsChildOf(player.transform)) continue;
                GrabbableObject held = hit.GetComponentInParent<GrabbableObject>();
                if (held != null && held.playerHeldBy == player) continue;
                return false;
            }
            return true;
        }

        private static void RememberSafe(PlayerControllerB player)
        {
            if (Time.unscaledTime < nextSafeCheck) return;
            nextSafeCheck = Time.unscaledTime + .4f;
            if (!ClearAt(player, player.thisController.transform.position)) return;
            safePlayer = player;
            safeLevel = StartOfRound.Instance == null ? null : StartOfRound.Instance.currentLevel;
            safePosition = player.thisController.transform.position;
            hasSafePosition = true;
        }

        internal static void SetEnabled(bool value, bool recover = true)
        {
            if (value == Enabled) return;
            PlayerControllerB player = SoloAuthority.LocalPlayer;
            if (value)
            {
                if (!Available || !SoloAuthority.Allowed || player.thisController == null) return;
                hasSafePosition = false;
                nextSafeCheck = 0f;
                RememberSafe(player);
                Enabled = true;
                return;
            }
            Enabled = false;
            if (recover && player != null && player == safePlayer && !player.isPlayerDead && player.thisController != null &&
                StartOfRound.Instance != null && StartOfRound.Instance.currentLevel == safeLevel &&
                !ClearAt(player, player.thisController.transform.position) && hasSafePosition && ClearAt(player, safePosition))
            {
                player.thisController.transform.position = safePosition;
                player.fallValue = 0f;
                player.fallValueUncapped = 0f;
                SoloAdminPlugin.Log.LogInfo("Noclip returned the host to the last clear position.");
            }
            hasSafePosition = false;
            safePlayer = null;
            safeLevel = null;
        }

        // Replaces only the local controller's Move call. Normal movement remains untouched.
        public static CollisionFlags Move(CharacterController controller, Vector3 motion)
        {
            PlayerControllerB player = SoloAuthority.LocalPlayer;
            if (player == null || controller != player.thisController || !SoloAuthority.Allowed)
                return controller.Move(motion);
            if (PanelOpen && !Enabled) return controller.Move(new Vector3(0f, motion.y, 0f));
            if (PanelOpen) { player.fallValue = 0f; player.fallValueUncapped = 0f; return CollisionFlags.None; }
            if (!Enabled) return controller.Move(motion);
            if (player.inTerminalMenu || player.inSpecialMenu || player.inSpecialInteractAnimation ||
                player.isTypingChat || player.isClimbingLadder ||
                (player.quickMenuManager != null && player.quickMenuManager.isMenuOpen))
                return controller.Move(motion);

            Camera camera = player.gameplayCamera;
            Keyboard keyboard = Keyboard.current;
            if (camera == null || keyboard == null) return CollisionFlags.None;
            RememberSafe(player);
            Vector2 input = player.moveInputVector;
            Vector3 direction = camera.transform.forward * input.y + camera.transform.right * input.x;
            if (keyboard.spaceKey.isPressed) direction += Vector3.up;
            if (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed) direction -= Vector3.up;
            float boost = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed ? 2f : 1f;
            controller.transform.position += Vector3.ClampMagnitude(direction, 1f) * Speed * boost * Time.deltaTime;
            player.fallValue = 0f;
            player.fallValueUncapped = 0f;
            return CollisionFlags.None;
        }
    }
}
