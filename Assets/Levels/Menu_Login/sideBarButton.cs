using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;

public class sideBarButton : MonoBehaviour
{
  public List<Button> buttons = new List<Button>();
  public List<GameObject> panels = new List<GameObject>();
  public TextMeshProUGUI welcomeText;
  void Start()
  {
    for (int i = 0; i < buttons.Count; i++)
    {
      int index = i;
      buttons[i].onClick.AddListener(() => OnButtonClick(index));
    }
    UnityEngine.Debug.Log("SideBarButton initialized with " + Utils.username + " and " + Utils.email);
    if (welcomeText != null)
    {
      welcomeText.text = "歡迎 " + Utils.username + "！";
    }
  }


  public void OnButtonClick(int clickedIndex)
  {
    if (welcomeText != null)
    {
      welcomeText.text = "歡迎 " + Utils.username + "！";
    }
    TextMeshProUGUI clickedText = buttons[clickedIndex].GetComponentInChildren<TextMeshProUGUI>();
    if (clickedText != null)
    {
      clickedText.color = new Color32(255, 255, 255, 255);
    }
    GameObject clickedPanel = panels[clickedIndex];
    if (clickedPanel != null)
    {
      clickedPanel.SetActive(true);
    }
    Image clickedImg = buttons[clickedIndex].GetComponent<Image>();
    if (clickedImg != null)
    {
      clickedImg.color = new Color32(206, 255, 153, 255);
    }
    for (int j = 0; j < buttons.Count; j++)
    {
      if (j != clickedIndex)
      {
        TextMeshProUGUI otherText = buttons[j].GetComponentInChildren<TextMeshProUGUI>();
        if (otherText != null)
        {
          otherText.color = new Color32(255, 255, 255, 100);
        }
        Image otherImg = buttons[j].GetComponent<Image>();
        if (otherImg != null)
        {
          otherImg.color = new Color32(67, 71, 64, 100);
        }
        GameObject otherPanel = panels[j];
        if (otherPanel != null)
        {
          otherPanel.SetActive(false);
        }
      }
    }
  }
}
