using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using System.Collections.Generic;
public class DropDown : MonoBehaviour
{
  public int start, end;
  public Transform content;
  public TextMeshProUGUI valueText;
  public string unit = "";
  public bool reverse = false; // If true, the list will be in descending order
  public GameObject dropdownPanel;
  private void Awake()
  {
    valueText.text = (reverse ? end.ToString() : start.ToString()) + unit;

    for (int i = start; i <= end; i++)
    {
      GameObject item = new GameObject("Item_" + i);
      item.transform.SetParent(content);
      TextMeshProUGUI text = item.AddComponent<TextMeshProUGUI>();
      text.text = i.ToString();
      text.fontSize = 40;
      text.alignment = TextAlignmentOptions.Center;
      text.color = new Color(0.4156863f, 0.2509804f, 0.6352941f);

      item.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 52);
      item.GetComponent<RectTransform>().localScale = Vector3.one;

      item.AddComponent<Button>().onClick.AddListener(() =>
      {
        valueText.text = text.text + unit;
        dropdownPanel.SetActive(false);
      });

      if (i == end) continue; // Don't add a line after the last item
      GameObject line = new GameObject("Line");
      line.transform.SetParent(content);
      line.AddComponent<RectTransform>().sizeDelta = new Vector2(0, 3);
      line.GetComponent<RectTransform>().localScale = Vector3.one;
      line.AddComponent<Image>().color = new Color(0.4156863f, 0.2509804f, 0.6352941f, 0.8f);
    }

    if (reverse) content.GetComponent<VerticalLayoutGroup>().reverseArrangement = true;

    content.GetComponent<RectTransform>().sizeDelta = new Vector2(0, (end - start + 1) * 48);
  }

  // Click outside to close
  private void Update()
  {
    if (!dropdownPanel.activeSelf) return;

    if ((Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
        (Touchscreen.current != null && Touchscreen.current.press.wasPressedThisFrame))
      if (!IsPointerOverPanel()) dropdownPanel.SetActive(false);
  }

  private bool IsPointerOverPanel()
  {
    PointerEventData pointerData = new PointerEventData(EventSystem.current) { position = Mouse.current?.position.ReadValue() ?? Touchscreen.current?.position.ReadValue() ?? Vector2.zero };
    List<RaycastResult> results = new List<RaycastResult>();

    GraphicRaycaster raycaster = dropdownPanel.GetComponentInParent<Canvas>()?.GetComponent<GraphicRaycaster>();
    if (raycaster != null)
    {
      raycaster.Raycast(pointerData, results);

      foreach (RaycastResult result in results)
        if (result.gameObject == dropdownPanel || result.gameObject.transform.IsChildOf(dropdownPanel.transform))
          return true;
    }

    return false;
  }

  public int GetValue()
  {
    string text = valueText.text.Replace(unit, "");
    if (int.TryParse(text, out int value))
      return value;
    return reverse ? end : start; // Default to start or end based on reverse
  }
}
