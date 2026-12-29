using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class Avatar : MonoBehaviour
{
  private Dictionary<string, Image> posDict;
  private void Awake()
  {
    posDict = new Dictionary<string, Image>()
    {
      // 0, 1 are body and leg
      { "hair",this.transform.GetChild(2).GetComponent<Image>()},
      { "mouth", this.transform.GetChild(3).GetComponent<Image>()},
      { "eyes", this.transform.GetChild(4).GetComponent<Image>()},
      { "nose", this.transform.GetChild(5).GetComponent<Image>() },
      { "glasses", this.transform.GetChild(6).GetComponent<Image>() },
      { "costume", this.transform.GetChild(7).GetComponent<Image>()},
      { "pants", this.transform.GetChild(8).GetComponent<Image>() },
      { "suits", this.transform.GetChild(9).GetComponent<Image>() }
    };
  }
  public static PlayerJson guest => PlayerJson.Instance;

  public void Start() { LoadAvatarFromPlayerPrefs(); }

  public void Set(string position, string cloth)
  {
    if (posDict.ContainsKey(position))
    {
      Image img = posDict[position];
      if (cloth == "none")
        img.enabled = false;
      else
      {
        if (position == "suits")
        {
          // Disable other clothing items when a suit is worn
          posDict["costume"].enabled = false;
          posDict["pants"].enabled = false;
        }
        else if (position == "costume" || position == "pants")
        {
          // Disable suit when costume or pants are worn
          posDict["suits"].enabled = false;
          posDict["mouth"].enabled = true; // Ensure mouth is enabled when not wearing suits
        }

        // Special handling for suits
        if (position == "suits")
        {
          if (cloth == "MA_boy" || cloth == "MA_girl")
            this.transform.GetChild(0).GetComponent<Image>().enabled = false;
          else
            this.transform.GetChild(0).GetComponent<Image>().enabled = true;

          if (cloth == "WM")
            posDict["mouth"].enabled = false;
          else
            posDict["mouth"].enabled = true;
        }

        // Special handling for mouth when wearing WM suits
        if (position == "mouth" && posDict["suits"].enabled && GetCurrentCloth("suits") == "WM")
          return; // Keep mouth disabled if WM suit is currently worn

        Sprite sprite = Resources.Load<Sprite>($"Change_Clothes/{position}/{cloth}");
        if (sprite != null) { img.sprite = sprite; img.enabled = true; }
        else Debug.LogWarning($"Sprite not found for position: {position}, cloth: {cloth}");
      }
    }
    else Debug.LogWarning($"Position not found: {position}");
  }

  public string GetCurrentCloth(string position)
  {
    if (posDict.ContainsKey(position))
    {
      Image img = posDict[position];
      if (img.sprite != null && img.enabled)
        return img.sprite.name;
      else
        return "none";
    }
    else
    {
      Debug.LogWarning($"Position not found: {position}");
      return null;
    }
  }

  private void LoadAvatarFromPlayerPrefs()
  {
    foreach (var pos in posDict.Keys)
    {
      if (pos == "costume" || pos == "pants" || pos == "suits")
        continue;
      string cloth = guest[pos];
      if (!string.IsNullOrEmpty(cloth))
        Set(pos, cloth);
    }

    if (guest["wearSuits"] == "true")
      Set("suits", guest["suits"]);
    else
    {
      string costume = guest["costume"];
      string pants = guest["pants"];
      Set("costume", costume);
      Set("pants", pants);
    }
  }

}
