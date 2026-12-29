using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class Feedback : MonoBehaviour
{
  public Image imageW;
  public Image imageC;
  public TextMeshProUGUI text;
  public void Show(bool isCorrect)
  {
    this.gameObject.SetActive(true);
    imageW.gameObject.SetActive(!isCorrect);
    imageC.gameObject.SetActive(isCorrect);
    if (text) text.text = isCorrect ? "成功!" : "失敗!";

    StartCoroutine(Fade());
  }

  public IEnumerator Fade()
  {
    SetOpacity(1);
    yield return new WaitForSeconds(0.25f);
    for (float i = 1; i >= 0; i -= Time.deltaTime)
    {
      SetOpacity(i);
      yield return null;
    }

    this.gameObject.SetActive(false);
    SetOpacity(1);
  }

  private void SetOpacity(float opacity)
  {
    imageW.color = new Color(1, 1, 1, opacity);
    imageC.color = new Color(1, 1, 1, opacity);
    if (text) text.color = new Color(1, 1, 1, opacity);
  }
}
