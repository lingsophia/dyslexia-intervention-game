using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ProgressCircle : MonoBehaviour
{
  public void SetProgress(float progress)
  {
    this.transform.GetChild(1).GetComponent<Image>().fillAmount = progress;
    this.transform.GetChild(2).GetChild(0).GetChild(0).GetComponent<TextMeshProUGUI>().text = Mathf.RoundToInt(progress * 100).ToString() + " <size=50%>%</size>";
  }
}
