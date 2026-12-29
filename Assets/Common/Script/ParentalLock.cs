using UnityEngine;
using UnityEngine.Events;

// Reusable parental lock prefab (Assets/Common/Prefab/ParentalLock.prefab).
// Same challenge as the login-scene gate and the intervention_game research
// version: four independent random digits 0-9 rendered as traditional Chinese
// financial numerals, transcribed to Arabic digits by an adult. A fresh
// challenge is generated every time the panel opens; nothing is persisted.
//
// Usage: SetLink(url) + wire the confirm button to OpenLink to gate an
// outbound link, or listen on onPassed for any other gated action.
public class ParentalLock : MonoBehaviour
{
  public TMPro.TMP_InputField inputField;
  public TMPro.TMP_Text numberText;
  public GameObject warning;
  public RectTransform panel;
  public UnityEvent onPassed;
  private int[] selectedNumbers = new int[4];
  private readonly string[] chineseNumbers = { "零", "壹", "貳", "參", "肆", "伍", "陸", "柒", "捌", "玖" };
  private string link;

  void Update()
  {
    if (inputField.isFocused)
    {
      warning.SetActive(false);
      panel.pivot = new Vector2(0.5f, 1);
      panel.anchorMin = new Vector2(0.5f, 1);
      panel.anchorMax = new Vector2(0.5f, 1);
      panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, 200);
    }
    else
    {
      panel.pivot = new Vector2(0.5f, 0.5f);
      panel.anchorMin = new Vector2(0.5f, 0.5f);
      panel.anchorMax = new Vector2(0.5f, 0.5f);
      panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, 0);
    }
  }

  void OnEnable()
  {
    for (int i = 0; i < selectedNumbers.Length; i++)
      selectedNumbers[i] = Random.Range(0, 10);
    inputField.text = "";
    numberText.text = string.Join(" ", System.Array.ConvertAll(selectedNumbers, n => chineseNumbers[n]));
  }

  private bool CheckInput()
  {
    if (inputField.text != string.Join("", selectedNumbers))
    {
      warning.SetActive(true);
      return false;
    }
    else warning.SetActive(false);
    return true;
  }

  // Kept under this name because the prefab's confirm button is wired to it.
  // In the research build it is a generic "gate passed" confirm, not a store link.
  public void OpenFullVer()
  {
    if (!CheckInput()) return;
    onPassed?.Invoke();
  }

  public void SetLink(string link)
  {
    this.link = link;
  }

  public void OpenLink()
  {
    if (!CheckInput()) return;
    if (!string.IsNullOrEmpty(link)) Application.OpenURL(link);
    onPassed?.Invoke();
  }
}
