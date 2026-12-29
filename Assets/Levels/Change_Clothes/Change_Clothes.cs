using UnityEngine;
using UnityEngine.UI;
using System.IO;
using System.Collections.Generic;

public class Change_Clothes : MonoBehaviour
{
  public Avatar avatar;
  public Image BG;
  public GameObject mirror, mirrorBase, BtnPrefab, toSuitsBtn;
  public List<RectTransform> clothesPanel;
  public List<RectTransform> hairBtns, eyeBtns, glassesBtns, noseBtns, mouthBtns, costumeBtns, pantsBtns, suitsBtns;
  private Dictionary<string, List<RectTransform>> clothesBtnMap = new Dictionary<string, List<RectTransform>>();
  private Dictionary<string, List<string>> clothesDictionary = new Dictionary<string, List<string>>()
  {
    { "hair", new List<string> { "hair1", "hair2", "hair3", "hair4", "hair5", "hair6", "none" } },
    { "mouth", new List<string> { "mouth1", "mouth2", "mouth3", "mouth4", "mouth5", "mouth6" } },
    { "eyes", new List<string> { "eye1", "eye2", "eye3", "eye4", "eye5", "eye6" } },
    { "nose", new List<string> { "nose1", "nose2", "nose3", "nose4" , "none" } },
    { "glasses", new List<string> { "glasses", "none" } },
    { "costume", new List<string> { "uniform_blueRibbon", "uniform_blueTie", "uniform_redRibbon", "uniform_redTie", "uniform_white" } },
    { "pants", new List<string> { "IMG_0944", "IMG_0945", "IMG_0946", "IMG_0947", "IMG_0948", "IMG_0949" } },
    { "suits", new List<string> { } }, // The user only unlocks suits when game is completed
 // { "suits", new List<string> { "BrickSkirt", "BrickTrousers", "click_boy", "click_girl", "cook", "Dot",
    //                               "Fantasy_bear2", "IMG_2924", "IMG_3256", "MA_boy", "MA_girl", "MA_SX", "OPC_boy", "OPC_girl",
    //                               "OR_boy", "OR_girl", "ORSub_Boy", "ORSub_Girl", "PA", "PA_Onset_boy", "PA_Onset_girl",
    //                               "pitch_clothes", "rhythm_boy", "rhythm_girl", "sushi", "WM" } }
  };
  private List<string> faceClothes = new List<string> { "hair", "glasses", "eyes", "nose", "mouth" };
  private Dictionary<string, int> clothesYPosMap = new Dictionary<string, int>()
  {
    {"hair", -89},
    {"eyes", -150},
    {"glasses", -170},
    {"nose", -115},
    {"mouth", -62},
    {"pants", 270},
    {"costume", 80},
    {"suits", 0}
  };
  public static PlayerJson guest => PlayerJson.Instance;

  private Dictionary<string, int> currentIndices = new Dictionary<string, int>();
  private bool wearSuitsPreview = false;

  private void Start()
  {
    // Fetch unlocked suits from PlayerJson and update clothesDictionary
    string suitUnlockedStr = guest["suitUnlocked"];
    toSuitsBtn.SetActive(false);
    if (!string.IsNullOrEmpty(suitUnlockedStr))
    {
      string[] unlockedSuits = suitUnlockedStr.Split(',');
      clothesDictionary["suits"] = new List<string>(unlockedSuits);

      toSuitsBtn.SetActive(true);
    }

    // Initialize currentIndices with current guest values
    foreach (var pos in clothesDictionary.Keys)
    {
      string cloth = guest[pos];
      int index = clothesDictionary[pos].FindIndex(x => x == cloth);
      if (index == -1) index = 0; // Default to first if not found
      currentIndices[pos] = index;
    }
    wearSuitsPreview = guest["wearSuits"] == "true";

    foreach (var pos in clothesDictionary.Keys)
    {
      GameObject leftBtn = Instantiate(BtnPrefab, clothesPanel[0]);
      GameObject rightBtn = Instantiate(BtnPrefab, clothesPanel[1]);
      RectTransform rightArrow = rightBtn.transform.GetChild(0).GetComponent<RectTransform>();
      rightArrow.rotation = Quaternion.Euler(0, 180, 0);
      rightArrow.anchorMax = new Vector2(1, 0.5f);
      rightArrow.anchorMin = new Vector2(1, 0.5f);
      rightArrow.anchoredPosition = new Vector2(-rightArrow.anchoredPosition.x, 0);

      // Set button image positions based on clothing type
      leftBtn.transform.GetChild(1).GetComponent<RectTransform>().anchoredPosition =
        new Vector2(leftBtn.transform.GetChild(1).GetComponent<RectTransform>().anchoredPosition.x, clothesYPosMap[pos]);
      rightBtn.transform.GetChild(1).GetComponent<RectTransform>().anchoredPosition =
        new Vector2(rightBtn.transform.GetChild(1).GetComponent<RectTransform>().anchoredPosition.x - 60, clothesYPosMap[pos]);

      leftBtn.GetComponent<Button>().onClick.AddListener(() => PreviousCloth(pos));
      rightBtn.GetComponent<Button>().onClick.AddListener(() => NextCloth(pos));

      leftBtn.name = $"{pos}_Left";
      rightBtn.name = $"{pos}_Right";
      clothesBtnMap[pos] = new List<RectTransform> { leftBtn.GetComponent<RectTransform>(), rightBtn.GetComponent<RectTransform>() };

      // Shrink hair size
      if (pos == "hair")
        clothesBtnMap[pos].ForEach(btn => btn.transform.GetChild(1).localScale = new Vector3(0.5f, 0.5f, 1f));
    }


    if (LevelManager.isNewSuit == true)
    {
      LevelManager.isNewSuit = false;
      ToSuits();
    }
    else ToClothes();
  }

  // Window Size listener
  private float panelHeight = 0f;
  private void Update()
  {
    if (panelHeight == clothesPanel[0].rect.height) return;

    Debug.Log("Window size changed, updating button sizes.");
    panelHeight = clothesPanel[0].rect.height;
    foreach (var pos in clothesBtnMap.Keys)
    {
      if (pos == "costume" || pos == "pants")
      {
        clothesBtnMap["costume"].ForEach(btn => btn.sizeDelta = new Vector2(btn.sizeDelta.x, panelHeight / 2));
        clothesBtnMap["pants"].ForEach(btn => btn.sizeDelta = new Vector2(btn.sizeDelta.x, panelHeight / 2));
      }
      else if (pos == "suits")
        clothesBtnMap[pos].ForEach(btn => btn.sizeDelta = new Vector2(btn.sizeDelta.x, panelHeight));
      else
        clothesBtnMap[pos].ForEach(btn => btn.sizeDelta = new Vector2(btn.sizeDelta.x, panelHeight / 5));
    }

    clothesBtnMap["pants"].ForEach(btn => btn.anchoredPosition = new Vector2(btn.anchoredPosition.x, -panelHeight / 2));

    for (int i = 0; i < faceClothes.Count; i++)
      clothesBtnMap[faceClothes[i]].ForEach(btnRect => btnRect.anchoredPosition = new Vector2(btnRect.anchoredPosition.x, -panelHeight / 5 * i));
  }


  public void NextCloth(string pos) { ChangeCloth(pos, 1); }
  public void PreviousCloth(string pos) { ChangeCloth(pos, -1); }
  public void ToClothes()
  {
    BG.color = new Color(1f, 1f, 1f);
    BG.sprite = Resources.Load<Sprite>("Change_Clothes/BG_clothes");
    mirror.SetActive(false);
    mirrorBase.SetActive(false);
    RectTransform avatarRect = avatar.GetComponent<RectTransform>();
    avatarRect.offsetMin = new Vector2(avatarRect.offsetMin.x, 0);

    SetBtnActive(new List<string> { "costume", "pants" });
  }
  public void ToSuits()
  {
    BG.color = new Color(1f, 1f, 1f);
    BG.sprite = Resources.Load<Sprite>("Change_Clothes/BG_suits");
    mirror.SetActive(false);
    mirrorBase.SetActive(false);
    RectTransform avatarRect = avatar.GetComponent<RectTransform>();
    avatarRect.offsetMin = new Vector2(avatarRect.offsetMin.x, 0);

    SetBtnActive(new List<string> { "suits" });
  }

  public void ToFace()
  {
    BG.color = new Color(0.2f, 0.2f, 0.2f);
    BG.sprite = null;
    mirror.SetActive(true);
    mirrorBase.SetActive(true);
    RectTransform avatarRect = avatar.GetComponent<RectTransform>();
    avatarRect.offsetMin = new Vector2(avatarRect.offsetMin.x, -360);

    SetBtnActive(faceClothes);
  }

  private void SetBtnActive(List<string> btns)
  {
    foreach (var pos in clothesBtnMap.Keys)
    {
      var isActive = btns.Contains(pos);
      clothesBtnMap[pos].ForEach(btn => btn.gameObject.SetActive(isActive));
      if (isActive) LoadBtnsImages(pos);
    }
  }

  private void ChangeCloth(string pos, int diff)
  {
    int current = currentIndices[pos] + diff;
    if (current < 0)
      current = clothesDictionary[pos].Count - 1;
    else if (current >= clothesDictionary[pos].Count)
      current = 0;
    currentIndices[pos] = current;

    if (pos == "costume" || pos == "pants")
    {
      wearSuitsPreview = false;
      avatar.Set("pants", clothesDictionary["pants"][currentIndices["pants"]]);
      avatar.Set("costume", clothesDictionary["costume"][currentIndices["costume"]]);
    }
    else if (pos == "suits")
    {
      wearSuitsPreview = true;
      avatar.Set("suits", clothesDictionary[pos][current]);
    }
    else
    {
      avatar.Set(pos, clothesDictionary[pos][current]);
    }

    LoadBtnsImages(pos);
  }

  private void LoadBtnsImages(string pos)
  {
    int current = currentIndices[pos];
    for (int i = 0; i < 2; i++)
    {
      int newIndex = current + (i % 2 == 0 ? -1 : 1);
      if (newIndex < 0)
        newIndex = clothesDictionary[pos].Count - 1;
      else if (newIndex >= clothesDictionary[pos].Count)
        newIndex = 0;

      bool isNone = clothesDictionary[pos][newIndex] == "none";
      clothesBtnMap[pos][i].GetChild(1).GetComponent<Image>().enabled = !isNone;
      if (isNone) continue;

      Sprite sprite = Resources.Load<Sprite>($"Change_Clothes/{pos}/{clothesDictionary[pos][newIndex]}");
      if (sprite != null)
        clothesBtnMap[pos][i].GetChild(1).GetComponent<Image>().sprite = sprite;
      else
        Debug.LogWarning($"Sprite not found for {pos} at index {newIndex}: {clothesDictionary[pos][newIndex]}");
    }
  }

  public void Save()
  {
    foreach (var pos in clothesDictionary.Keys)
    {
      guest[pos] = clothesDictionary[pos][currentIndices[pos]];
    }
    guest["wearSuits"] = wearSuitsPreview.ToString().ToLower();
  }
}
