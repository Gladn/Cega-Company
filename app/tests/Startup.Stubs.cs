using System;
using UnityEngine;

// Stand-ins for the UI and coroutine APIs used by CEGA's startup lifecycle.
// Time advances only when the test pumps the pending startup coroutine.
namespace UnityEngine
{
    public class Coroutine { }
    public class WaitForEndOfFrame { }
    public class CanvasGroup : Behaviour { public float alpha = 1; public bool ignoreParentGroups; }
    public class Canvas : Behaviour
    {
        public static event Action willRenderCanvases;
        public RenderMode renderMode;
        public int sortingOrder;
        public bool overrideSorting;
    }
    public enum RenderMode { ScreenSpaceOverlay }
    public enum TextAnchor { MiddleCenter }
    public enum FontStyle { Bold }
    public class Font : UnityEngine.Object { }
    public class Texture2D : UnityEngine.Object { public int width, height; }
    public struct Color
    {
        public static Color white, black;
        public Color(float r, float g, float b, float a = 1) { }
    }
    public struct Vector2
    {
        public static Vector2 zero, one = new Vector2(1,1);
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }
    public struct Rect { public float width, height; }
    public static class QualitySettings { public static string activeColorSpace; }
    public static partial class Resources { public static T GetBuiltinResource<T>(string name) where T:new() { return new T(); } }
    public static partial class Mathf
    {
        public static float Min(float a, float b) { return Math.Min(a,b); }
        public static float PingPong(float t, float length) { return length - Math.Abs(t % (2 * length) - length); }
    }
    public partial class GameObject
    {
        public GameObject(string name, params Type[] types) : this(name)
        {
            foreach (Type type in types)
            {
                var component = (Component)Activator.CreateInstance(type);
                component.gameObject = this;
                components[type] = component;
                if (component is Transform) transform = (Transform)component;
            }
        }
        public bool activeInHierarchy { get { return active; } }
        public void SetActive(bool value) { active = value; }
    }
    public partial class RectTransform
    {
        public Rect rect;
        public Vector2 anchorMin, anchorMax, offsetMin, offsetMax, pivot, sizeDelta, anchoredPosition;
    }
    public partial class Transform
    {
        public bool IsChildOf(Transform ancestor)
        {
            for (Transform current = this; current != null; current = current.parent)
                if (current == ancestor) return true;
            return false;
        }
    }
    public partial class Component
    {
        public T[] GetComponentsInChildren<T>(bool inactive) where T:Component
        { return gameObject.GetComponentsInChildren<T>(inactive); }
    }
}
namespace UnityEngine.SceneManagement
{
    public partial struct Scene
    {
        public static bool operator ==(Scene a, Scene b) { return a.roots == b.roots && a.name == b.name; }
        public static bool operator !=(Scene a, Scene b) { return !(a == b); }
        public override bool Equals(object obj) { return obj is Scene && this == (Scene)obj; }
        public override int GetHashCode() { return roots == null ? 0 : roots.GetHashCode(); }
    }
}
namespace UnityEngine.Rendering
{
    public static class SplashScreen
    {
        public enum StopBehavior { StopImmediate }
        public static bool isFinished;
        public static void Stop(StopBehavior behavior) { isFinished = true; }
    }
}
namespace UnityEngine.UI
{
    public class CanvasScaler : Component
    {
        public enum ScaleMode { ScaleWithScreenSize }
        public ScaleMode uiScaleMode;
        public Vector2 referenceResolution;
    }
    public class CanvasRenderer { public bool cull; }
    public class Graphic : Behaviour
    {
        public bool raycastTarget;
        public Color color;
        public CanvasRenderer canvasRenderer = new CanvasRenderer();
        public RectTransform rectTransform { get { return GetComponent<RectTransform>(); } }
    }
    public class Image : Graphic { }
    public class RawImage : Graphic { public Texture2D texture; }
    public class Text : Graphic
    {
        public Font font;
        public string text;
        public int fontSize;
        public TextAnchor alignment;
        public FontStyle fontStyle;
    }
    public class Button : Behaviour
    {
        public class Click
        {
            public MonoBehaviour owner;
            public int GetPersistentEventCount() { return owner == null ? 0 : 1; }
            public UnityEngine.Object GetPersistentTarget(int i) { return owner; }
            public string GetPersistentMethodName(int i) { return "ChooseLaunchOption"; }
        }
        public Click onClick = new Click();
        public bool interactable = true;
        public bool IsInteractable() { return interactable; }
    }
}
namespace TMPro { public class TMP_Text : UnityEngine.UI.Graphic { public string text; } }
