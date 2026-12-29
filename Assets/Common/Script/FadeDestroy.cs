using UnityEngine;
using System.Collections;

public class FadeDestroy : MonoBehaviour
{
  public void Destroy(float delay = 0f, float time = 1f)
  {
    StartCoroutine(Fade(true, delay, time));
  }
  public void FadeOut(float delay = 0f, float time = 1f)
  {
    StartCoroutine(Fade(false, delay, time));
  }


  private IEnumerator Fade(bool isDestroy, float delay, float time)
  {
    if (delay > 0f)
      yield return new WaitForSeconds(delay);

    this.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
    var image = this.GetComponent<UnityEngine.UI.Image>();
    for (float i = 1; i >= 0; i -= Time.deltaTime / time)
    {
      image.color = new Color(image.color.r, image.color.g, image.color.b, i);
      foreach (var child in this.GetComponentsInChildren<UnityEngine.UI.Image>())
        child.color = new Color(child.color.r, child.color.g, child.color.b, i);

      foreach (var child in this.GetComponentsInChildren<TMPro.TextMeshProUGUI>())
        child.color = new Color(child.color.r, child.color.g, child.color.b, i);
      yield return null;
    }

    if (isDestroy)
    {
      Destroy(this.gameObject);
    }
    else
    {
      // Reset color
      image.color = new Color(image.color.r, image.color.g, image.color.b, 1);
      foreach (var child in this.GetComponentsInChildren<UnityEngine.UI.Image>())
        child.color = new Color(child.color.r, child.color.g, child.color.b, 1);

      foreach (var child in this.GetComponentsInChildren<TMPro.TextMeshProUGUI>())
        child.color = new Color(child.color.r, child.color.g, child.color.b, 1);

      this.gameObject.SetActive(false);
    }
  }
}
