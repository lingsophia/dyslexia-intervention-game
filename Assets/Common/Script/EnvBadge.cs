using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class EnvBadge : MonoBehaviour, IPointerClickHandler
{
  private const int KindFontSize = 16;
  private const int UrlFontSize = 28;

  private RectTransform pillRt;
  private Text kindLabel;
  private Text urlLabel;
  private string kindName;
  private string url;
  private BackendEnv env;
  private bool expanded = true;

  [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
  private static void Boot()
  {
    BackendEnv backendEnv = Api.Classify(Api.BasePath);
    BackendEnv authEnv = Api.Classify(Api.AuthUrl);
    bool showBackend = backendEnv != BackendEnv.Production;
    bool showAuth = !string.IsNullOrEmpty(Api.AuthUrl) && authEnv != BackendEnv.Production;
    if (!showBackend && !showAuth)
      return;

    GameObject root = new GameObject("EnvBadge");
    DontDestroyOnLoad(root);

    Canvas canvas = root.AddComponent<Canvas>();
    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
    canvas.sortingOrder = 32767;

    CanvasScaler scaler = root.AddComponent<CanvasScaler>();
    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
    scaler.referenceResolution = new Vector2(1920, 1080);
    scaler.matchWidthOrHeight = 0.5f;

    root.AddComponent<GraphicRaycaster>();

    GameObject stack = new GameObject("Stack");
    stack.transform.SetParent(root.transform, false);

    RectTransform stackRt = stack.AddComponent<RectTransform>();
    stackRt.anchorMin = new Vector2(1f, 1f);
    stackRt.anchorMax = new Vector2(1f, 1f);
    stackRt.pivot = new Vector2(1f, 1f);
    stackRt.anchoredPosition = new Vector2(-24f, -24f);

    VerticalLayoutGroup stackLayout = stack.AddComponent<VerticalLayoutGroup>();
    stackLayout.spacing = 8f;
    stackLayout.childAlignment = TextAnchor.UpperRight;
    stackLayout.childControlWidth = true;
    stackLayout.childControlHeight = true;
    stackLayout.childForceExpandWidth = false;
    stackLayout.childForceExpandHeight = false;

    ContentSizeFitter stackFitter = stack.AddComponent<ContentSizeFitter>();
    stackFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
    stackFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

    if (showBackend)
      CreatePill(stack.transform, "BACKEND", Api.BackendUrl, backendEnv);
    if (showAuth)
      CreatePill(stack.transform, "AUTH", Api.AuthUrl, authEnv);
  }

  private static void CreatePill(Transform parent, string kind, string url, BackendEnv env)
  {
    GameObject pill = new GameObject(kind + "Pill");
    pill.transform.SetParent(parent, false);

    RectTransform pillRt = pill.AddComponent<RectTransform>();

    Image image = pill.AddComponent<Image>();
    image.color = PillColor(env);
    image.raycastTarget = true;

    VerticalLayoutGroup layout = pill.AddComponent<VerticalLayoutGroup>();
    layout.padding = new RectOffset(16, 16, 10, 10);
    layout.spacing = 2f;
    layout.childAlignment = TextAnchor.MiddleRight;
    layout.childControlWidth = true;
    layout.childControlHeight = true;
    layout.childForceExpandWidth = false;
    layout.childForceExpandHeight = false;

    ContentSizeFitter fitter = pill.AddComponent<ContentSizeFitter>();
    fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
    fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

    Color textColor = LabelColor(env);
    Font font = LoadFont();

    Text kindText = CreateText(pill.transform, "Kind", font, KindFontSize, textColor);
    Text urlText = CreateText(pill.transform, "Url", font, UrlFontSize, textColor);

    EnvBadge badge = pill.AddComponent<EnvBadge>();
    badge.pillRt = pillRt;
    badge.kindLabel = kindText;
    badge.urlLabel = urlText;
    badge.kindName = kind;
    badge.url = string.IsNullOrEmpty(url) ? "(none)" : url;
    badge.env = env;
    badge.expanded = true;
    badge.Refresh();
  }

  private static Text CreateText(Transform parent, string name, Font font, int size, Color color)
  {
    GameObject go = new GameObject(name);
    go.transform.SetParent(parent, false);

    Text text = go.AddComponent<Text>();
    text.font = font;
    text.fontSize = size;
    text.fontStyle = FontStyle.Bold;
    text.alignment = TextAnchor.MiddleRight;
    text.color = color;
    text.raycastTarget = false;
    text.horizontalOverflow = HorizontalWrapMode.Overflow;
    text.verticalOverflow = VerticalWrapMode.Overflow;
    return text;
  }

  public void OnPointerClick(PointerEventData eventData)
  {
    ToggleExpanded();
  }

  private void Update()
  {
    if (EventSystem.current != null)
      return;
    if (!Input.GetMouseButtonDown(0))
      return;
    if (RectTransformUtility.RectangleContainsScreenPoint(pillRt, Input.mousePosition, null))
      ToggleExpanded();
  }

  private void ToggleExpanded()
  {
    expanded = !expanded;
    Refresh();
  }

  private void Refresh()
  {
    kindLabel.text = $"{kindName}  {Api.LabelFor(env, url)}";
    urlLabel.text = url;
    urlLabel.gameObject.SetActive(expanded);
  }

  private static Color PillColor(BackendEnv env)
  {
    switch (env)
    {
      case BackendEnv.Local:
        return new Color(0.18f, 0.80f, 0.44f, 0.92f);
      case BackendEnv.Preview:
        return new Color(0.95f, 0.77f, 0.06f, 0.92f);
      default:
        return new Color(0.45f, 0.45f, 0.48f, 0.92f);
    }
  }

  private static Color LabelColor(BackendEnv env)
  {
    switch (env)
    {
      case BackendEnv.Preview:
        return new Color(0.15f, 0.12f, 0.02f, 1f);
      default:
        return Color.white;
    }
  }

  private static Font LoadFont()
  {
    Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    if (font == null)
      font = Resources.GetBuiltinResource<Font>("Arial.ttf");
    if (font == null)
      font = Font.CreateDynamicFontFromOSFont("Arial", UrlFontSize);
    return font;
  }
}
