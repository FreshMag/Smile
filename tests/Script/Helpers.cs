using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Funzioni comuni agli script di collaudo.</summary>
public static class T
{
    public static void Say(object o) => FuHarness.Harness.Out.AppendLine(o == null ? "null" : o.ToString());
    public static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);

    public static IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        var t = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
        t.Apply();
        File.WriteAllBytes(Path.Combine(FuHarness.Harness.Dir, name + ".png"), t.EncodeToPNG());
        Object.Destroy(t);
    }

    public static GameObject Selected => Singleton<UIManager>.Instance.eventSystem.currentSelectedGameObject;

    public static void Submit() =>
        ExecuteEvents.Execute(Selected, new BaseEventData(Singleton<UIManager>.Instance.eventSystem), ExecuteEvents.submitHandler);

    public static void Move(MoveDirection dir)
    {
        var es = Singleton<UIManager>.Instance.eventSystem;
        ExecuteEvents.Execute(Selected, new AxisEventData(es) { moveDir = dir }, ExecuteEvents.moveHandler);
    }

    public static string Dump(Transform t, int depth = 0, int max = 12)
    {
        var sb = new StringBuilder();
        DumpTo(sb, t, depth, max);
        return sb.ToString();
    }

    private static void DumpTo(StringBuilder sb, Transform t, int depth, int max)
    {
        sb.Append(' ', depth * 2).Append(t.gameObject.activeSelf ? "" : "(off) ").Append(t.name);
        if (t is RectTransform r)
            sb.Append($" pos={r.anchoredPosition:F0} size={r.sizeDelta:F0} a={r.anchorMin:F1}-{r.anchorMax:F1} piv={r.pivot:F1} rect={r.rect.width:F0}x{r.rect.height:F0}");
        if (t.localScale != Vector3.one) sb.Append(" scale=" + t.localScale.ToString("F2"));
        foreach (var c in t.GetComponents<Component>())
        {
            if (c == null || c is Transform || c is CanvasRenderer) continue;
            sb.Append(" [").Append(c.GetType().Name);
            if (c is TMPro.TMP_Text x) sb.Append($" \"{x.text}\" font={x.font?.name} size={x.fontSize:F0} auto={x.enableAutoSizing} col={ColorUtility.ToHtmlStringRGBA(x.color)} al={x.alignment}");
            if (c is UnityEngine.UI.Image i) sb.Append($" spr={i.sprite?.name} type={i.type} col={ColorUtility.ToHtmlStringRGBA(i.color)}");
            if (c is Behaviour b && !b.enabled) sb.Append(" off");
            sb.Append(']');
        }
        sb.AppendLine();
        if (depth >= max) return;
        foreach (Transform c in t) DumpTo(sb, c, depth + 1, max);
    }
}
