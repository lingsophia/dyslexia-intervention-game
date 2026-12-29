using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;

public class Stage : MonoBehaviour
{
  public GameObject levelPanel, panelContent, levelButtonPrefab;
  // Simple Button+TMP label prefab, instantiated twice for freeMode-flagged games (Challenge/Free)
  public GameObject modeButtonPrefab;
  public RectTransform canvasRect;
  public Animation transitionAnim;
  public Transform pages;
  public Panel panel;
  private static PlayerJson guest => PlayerJson.Instance;
  private char[] level = new char[] { '一', '二', '三', '四', '五', '六', '七', '八', '九', '十' };
  private Dictionary<string, JArray> wrongAttemptDict;

  private void Start()
  {
    if (LevelManager.Instance.stage == 0) LevelManager.Instance.GoToScene("IslandMenu");

    if (LevelManager.Instance.transition)
    {
      transitionAnim.Play();
      LevelManager.Instance.transition = false;
    }

    if (LevelManager.Instance.completedGame != "")
    {
      panel.SetText("恭喜！新套裝已解鎖");
      panel.SetRedBtn("查看套裝", () => { LevelManager.Instance.GoToScene("Change_Clothes"); LevelManager.isNewSuit = true; });
      panel.SetGreenBtn("確定", () => { panel.ClosePanel(); });
      panel.OpenPanel();
      LevelManager.Instance.completedGame = "";
    }

    int pageCount = 0;
    if (pages != null)
      for (int i = 0; i < pages.childCount; i++)
      {
        bool isCurrentStage = pages.GetChild(i).name.StartsWith("Stage_" + LevelManager.Instance.stage);
        pages.GetChild(i).gameObject.SetActive(isCurrentStage);
        pageCount += isCurrentStage ? 1 : 0;
      }

    // Get canvas width and set pages height accordingly (assuming each page is 1920*1080)
    float canvasWidth = canvasRect.sizeDelta.x;
    pages.GetComponent<RectTransform>().sizeDelta = new Vector2(pages.GetComponent<RectTransform>().sizeDelta.x, canvasWidth / 1920 * 1080 * pageCount);

    if (guest["WrongAttemptData"] != null)
      wrongAttemptDict = JsonConvert.DeserializeObject<Dictionary<string, JArray>>(guest["WrongAttemptData"]);
  }

  public void OpenPanel(string gameDetails)
  {
    string gameName = gameDetails.Split(':')[0].Trim();

    int stage = LevelManager.Instance.stage - 1;
    if (gameName == "Record_WR" || gameName == "Record_RDN") stage = 4;
    var game = LevelManager.levelData[stage].Find(g => g["scene"] == gameName);

    if (game != null)
    {
      int startRange = 1;
      int endRange = int.Parse(game["levels"]);
      if (gameDetails.Contains(":"))
      {
        string range = gameDetails.Split(':')[1];
        startRange = int.Parse(range.Split('-')[0]);
        endRange = int.Parse(range.Split('-')[1]);
      }
      if (gameName == "MA_Char")
      {
        OpenMechanismPanel(game, new string[] { "第一關", "第二關", "第三關", "第四關" });
        return;
      }
      if (gameName == "OR_Radical")
      {
        OpenMechanismPanel(game, new string[] { "第一關", "第二關" });
        return;
      }
      if (gameName == "PA_Tone")
      {
        OpenMechanismPanel(game, new string[] { "第一關", "第二關" });
        return;
      }

      // freeMode-flagged games get a 2-button Challenge/Free panel instead of the
      // per-level list. Other games keep the existing per-level button loop below.
      if (game.TryGetValue("freeMode", out string freeModeFlag)
        && bool.TryParse(freeModeFlag, out bool hasFreeMode)
        && hasFreeMode)
      {
        OpenFreeModePanel(game);
        return;
      }

      HideLegacyNote();
      levelPanel.SetActive(true);
      // Delete all children of panelContent
      foreach (Transform child in panelContent.transform) Destroy(child.gameObject);

      levelPanel.GetComponentInChildren<TextMeshProUGUI>().text = game["name"];

      int height = 0;
      for (int i = startRange; i <= endRange; i++)
      {
        GameObject btn = Instantiate(levelButtonPrefab, panelContent.transform);

        height += 120; // 100 for button height + 20 for spacing

        // Set level text
        btn.transform.GetChild(1).GetComponent<TextMeshProUGUI>().text = "第" + level[i - 1] + "關";

        // Check if level is unlocked
        string[] unlockedData = guest[game["scene"]].Split(',');
        if (unlockedData.Length >= i)
        {
          float scrollableHeight = panel.GetComponent<RectTransform>().sizeDelta.y - panelContent.transform.parent.GetComponent<RectTransform>().sizeDelta.y + 300;
          float currentPos = Mathf.Clamp((i - startRange) * 120, 0, scrollableHeight);
          int status = int.Parse(unlockedData[i - 1]);
          // UnityEngine.Debug.Log($"Level {i} Game Name: {gameName} status: {status} Allowed: {(gameName == "Record_WR" || gameName == "Record_RDN" ? status == 1 : status > 0)}");
          btn.GetComponent<Button>().interactable = (gameName == "Record_WR" || gameName == "Record_RDN") ? status == 1 : status > 0;
          btn.GetComponent<Button>().onClick.AddListener(() =>
          {
            foreach (Transform child in panelContent.transform)
              if (child.GetComponent<RectTransform>().sizeDelta.y > 120)
              {
                TextMeshProUGUI btnText = child.GetChild(2).GetComponentInChildren<TextMeshProUGUI>();
                if (btnText != null)
                  btnText.text = btnText.text.Replace("最高 ", "");
                child.transform.GetChild(4).gameObject.SetActive(false);

                child.GetComponent<Button>().interactable = true;
                child.GetComponent<Animation>().Play("Shrink");
              }

            btn.GetComponent<Animation>().Play("Expand");
            panelContent.GetComponent<RectTransform>().sizeDelta = new Vector2(panelContent.GetComponent<RectTransform>().sizeDelta.x, height + 300);
            StartCoroutine(PositionPanel(btn.GetComponent<RectTransform>(), currentPos));
          });

          if (status == 2)
          {
            ShowStars(btn, game["scene"], i - 1);
          }
        }

        panelContent.GetComponent<RectTransform>().sizeDelta = new Vector2(panelContent.GetComponent<RectTransform>().sizeDelta.x, height);

        int levelIndex = i;
        Transform playBtn = btn.transform.GetChild(3).GetChild(1);

        playBtn.GetComponent<Button>().onClick.AddListener(() =>
          LevelManager.Instance.SetLevel(game["scene"], levelIndex - 1)
        );

        // if (wrongAttemptDict != null && wrongAttemptDict.ContainsKey(openedGame + "|" + i.ToString()))
        // {
        //   Transform retryBtn = btn.transform.GetChild(4).GetChild(0);
        //   retryBtn.gameObject.SetActive(true);
        //   retryBtn.GetComponent<Button>().onClick.AddListener(() =>
        //   {
        //     LevelManager.Instance.SetLevel(game["scene"], -levelIndex);
        //   });

        //   playBtn.GetChild(0).GetComponent<TextMeshProUGUI>().text = "重新挑戰";
        //   if (string.IsNullOrEmpty(guest["levelPanelTutorial"]) || guest["levelPanelTutorial"] == "false")
        //   {
        //     guest["levelPanelTutorial"] = "true";
        //     playBtn.GetChild(1).gameObject.SetActive(true);
        //     retryBtn.GetChild(1).gameObject.SetActive(true);
        //   }
        // }
      }
    }

  }

  // freeMode-flagged games: Challenge stays selectable until passed ("2"), when Free unlocks.
  private void OpenFreeModePanel(Dictionary<string, string> game)
  {
    string scene = game["scene"];

    HideLegacyNote();
    levelPanel.SetActive(true);
    foreach (Transform child in panelContent.transform) Destroy(child.gameObject);
    levelPanel.GetComponentInChildren<TextMeshProUGUI>().text = game["name"];

    string challengeState = guest[scene];
    bool freeUnlocked = guest[$"{scene}_Free"] == "1";

    GameObject challengeBtn = Instantiate(modeButtonPrefab, panelContent.transform);
    challengeBtn.GetComponentInChildren<TextMeshProUGUI>().text = "挑戰模式";
    challengeBtn.GetComponent<Button>().interactable = challengeState != "2";
    if (challengeState == "2")
      ShowStars(challengeBtn, scene, 0);
    challengeBtn.GetComponent<Button>().onClick.AddListener(() => ShowChallengeNoticePopup(scene, 0));

    GameObject freeBtn = Instantiate(modeButtonPrefab, panelContent.transform);
    freeBtn.GetComponentInChildren<TextMeshProUGUI>().text = "自由模式";
    freeBtn.GetComponent<Button>().interactable = freeUnlocked;
    freeBtn.GetComponent<Button>().onClick.AddListener(() => LevelManager.Instance.SetFreeMode(scene));

    panelContent.GetComponent<RectTransform>().sizeDelta = new Vector2(panelContent.GetComponent<RectTransform>().sizeDelta.x, 240);
  }

  private void OpenMechanismPanel(Dictionary<string, string> game, string[] mechanismNames)
  {
    string scene = game["scene"];
    HideLegacyNote();
    levelPanel.SetActive(true);
    foreach (Transform child in panelContent.transform) Destroy(child.gameObject);
    levelPanel.GetComponentInChildren<TextMeshProUGUI>().text = game["name"];

    string defaultProgress = string.Join(",", Enumerable.Repeat("0", mechanismNames.Length));
    if (defaultProgress.Length > 0) defaultProgress = "1" + defaultProgress.Substring(1);
    string[] progress = (guest[scene] ?? defaultProgress).Split(',');

    int height = 0;
    for (int i = 0; i < mechanismNames.Length; i++)
    {
      int mechanismIndex = i;
      GameObject btn = Instantiate(modeButtonPrefab, panelContent.transform);
      height += 120;

      btn.GetComponentInChildren<TextMeshProUGUI>().text = mechanismNames[i];

      int status = (progress.Length > i && int.TryParse(progress[i], out int s)) ? s : 0;
      btn.GetComponent<Button>().interactable = status > 0;

      btn.GetComponent<Button>().onClick.AddListener(() =>
      {
        OpenMechanismModeSelection(game, mechanismIndex, mechanismNames, status);
      });
    }

    panelContent.GetComponent<RectTransform>().sizeDelta = new Vector2(panelContent.GetComponent<RectTransform>().sizeDelta.x, height);
  }

  private void OpenMechanismModeSelection(Dictionary<string, string> game, int mechanismIndex, string[] mechanismNames, int status)
  {
    string scene = game["scene"];
    string mechanismName = mechanismNames[mechanismIndex];
    HideLegacyNote();
    foreach (Transform child in panelContent.transform) Destroy(child.gameObject);
    levelPanel.GetComponentInChildren<TextMeshProUGUI>().text = $"{game["name"]} - {mechanismName}";

    string[] progress = (guest[scene] ?? "1,0").Split(',');
    if (progress.Length > mechanismIndex && int.TryParse(progress[mechanismIndex], out int currentStatus))
    {
      status = currentStatus;
    }

    bool freeUnlocked = status == 2 || guest[$"{scene}_{mechanismIndex}_Free"] == "1";
    if (status == 2 && guest[$"{scene}_{mechanismIndex}_Free"] != "1")
    {
      guest[$"{scene}_{mechanismIndex}_Free"] = "1";
    }

    GameObject challengeBtn = Instantiate(modeButtonPrefab, panelContent.transform);
    challengeBtn.GetComponentInChildren<TextMeshProUGUI>().text = "挑戰模式";
    challengeBtn.GetComponent<Button>().interactable = status != 2;
    if (status == 2)
      ShowStars(challengeBtn, scene, mechanismIndex);
    challengeBtn.GetComponent<Button>().onClick.AddListener(() => ShowChallengeNoticePopup(scene, mechanismIndex));

    GameObject freeBtn = Instantiate(modeButtonPrefab, panelContent.transform);
    freeBtn.GetComponentInChildren<TextMeshProUGUI>().text = "自由模式";
    freeBtn.GetComponent<Button>().interactable = freeUnlocked;
    freeBtn.GetComponent<Button>().onClick.AddListener(() => LevelManager.Instance.SetFreeMode(scene, mechanismIndex));

    GameObject backBtn = Instantiate(modeButtonPrefab, panelContent.transform);
    backBtn.GetComponentInChildren<TextMeshProUGUI>().text = "返回";
    backBtn.GetComponent<Button>().interactable = true;
    backBtn.GetComponent<Button>().onClick.AddListener(() => OpenMechanismPanel(game, mechanismNames));

    panelContent.GetComponent<RectTransform>().sizeDelta = new Vector2(panelContent.GetComponent<RectTransform>().sizeDelta.x, 360);
  }

  private void HideLegacyNote()
  {
    if (levelPanel != null)
    {
      Transform oldNote = levelPanel.transform.Find("Panel_Image/Note");
      if (oldNote != null) oldNote.gameObject.SetActive(false);
    }
  }

  private GameObject challengeNoticePopup;
  private Button challengeNoticeCloseBtn;
  private TextMeshProUGUI challengeNoticeText;

  private void ShowChallengeNoticePopup(string scene, int levelIndex)
  {
    if (challengeNoticePopup == null)
    {
      CreateChallengeNoticePopup();
    }

    if (challengeNoticeText != null)
    {
      if (scene == "WM_Visual")
        challengeNoticeText.text = "若要游玩自由模式和解鎖下一個游戲，\n你必須完成挑戰模式3次。";
      else
        challengeNoticeText.text = "若要游玩自由模式和解鎖下一個游戲，\n你必須完成挑戰模式，\n並達到90%正確率，或游玩挑戰模式3次。";
    }

    if (challengeNoticeCloseBtn != null)
    {
      challengeNoticeCloseBtn.onClick.RemoveAllListeners();
      challengeNoticeCloseBtn.onClick.AddListener(() =>
      {
        challengeNoticePopup.SetActive(false);
        LevelManager.Instance.SetLevel(scene, levelIndex);
      });
    }

    challengeNoticePopup.SetActive(true);
  }

  private void CreateChallengeNoticePopup()
  {
    Transform canvasTransform = canvasRect != null ? canvasRect : transform;

    // 1. Root overlay (blocks clicks, darkens background)
    challengeNoticePopup = new GameObject("ChallengeNoticePopup", typeof(RectTransform), typeof(Image));
    challengeNoticePopup.transform.SetParent(canvasTransform, false);
    RectTransform rootRect = challengeNoticePopup.GetComponent<RectTransform>();
    rootRect.anchorMin = Vector2.zero;
    rootRect.anchorMax = Vector2.one;
    rootRect.offsetMin = Vector2.zero;
    rootRect.offsetMax = Vector2.zero;

    Image bgImg = challengeNoticePopup.GetComponent<Image>();
    bgImg.color = new Color(0f, 0f, 0f, 0.65f);
    bgImg.raycastTarget = true;

    // 2. Container
    GameObject container = new GameObject("Container", typeof(RectTransform));
    container.transform.SetParent(challengeNoticePopup.transform, false);
    RectTransform containerRect = container.GetComponent<RectTransform>();
    containerRect.anchorMin = new Vector2(0.5f, 0.5f);
    containerRect.anchorMax = new Vector2(0.5f, 0.5f);
    containerRect.pivot = new Vector2(0.5f, 0.5f);
    containerRect.sizeDelta = new Vector2(1650, 850);
    containerRect.anchoredPosition = Vector2.zero;

    // 3. Speech Bubble Box (created first so avatar can render on top if adjacent)
    GameObject bubbleObj = new GameObject("BubbleBox", typeof(RectTransform));
    bubbleObj.transform.SetParent(container.transform, false);
    RectTransform bubbleRect = bubbleObj.GetComponent<RectTransform>();
    bubbleRect.anchorMin = new Vector2(0.5f, 0.5f);
    bubbleRect.anchorMax = new Vector2(0.5f, 0.5f);
    bubbleRect.pivot = new Vector2(0.5f, 0.5f);
    bubbleRect.sizeDelta = new Vector2(1040, 520);
    bubbleRect.anchoredPosition = new Vector2(160, 25);

    // Bubble Image (flipped horizontally so pointer tail points towards character on left)
    GameObject bubbleImgObj = new GameObject("BubbleImage", typeof(RectTransform), typeof(Image));
    bubbleImgObj.transform.SetParent(bubbleObj.transform, false);
    RectTransform bubbleImgRect = bubbleImgObj.GetComponent<RectTransform>();
    bubbleImgRect.anchorMin = Vector2.zero;
    bubbleImgRect.anchorMax = Vector2.one;
    bubbleImgRect.offsetMin = Vector2.zero;
    bubbleImgRect.offsetMax = Vector2.zero;
    bubbleImgRect.localScale = new Vector3(-1f, 1f, 1f);

    Image bubbleImg = bubbleImgObj.GetComponent<Image>();
    Sprite bubbleSprite = Resources.Load<Sprite>("common/HintBubble");
    if (bubbleSprite != null)
    {
      bubbleImg.sprite = bubbleSprite;
      bubbleImg.preserveAspect = false;
    }
    else
    {
      bubbleImg.color = new Color(0.95f, 0.95f, 0.95f, 0.98f);
    }

    // 4. Character (Avatar) on the left (brought closer to the bubble)
    GameObject avatarPrefab = Resources.Load<GameObject>("common/Avatar");
    if (avatarPrefab != null)
    {
      GameObject avatarObj = Instantiate(avatarPrefab, container.transform);
      avatarObj.name = "CharacterAvatar";
      RectTransform avatarRect = avatarObj.GetComponent<RectTransform>();
      avatarRect.anchorMin = new Vector2(0f, 0f);
      avatarRect.anchorMax = new Vector2(0f, 1f);
      avatarRect.pivot = new Vector2(0.5f, 0.5f);
      avatarRect.anchoredPosition = new Vector2(335, -10);
      avatarRect.sizeDelta = new Vector2(500, 0);
    }

    // =========================================================================
    // 5. Text inside Bubble Box
    // Fine-tuning guide:
    // - offsetMin.x / offsetMax.x: Left / Right padding inside bubble
    // - offsetMin.y / offsetMax.y: Bottom / Top padding (increase both to move text UP)
    // - fontSizeMin / fontSizeMax: Font size range for auto-sizing
    // =========================================================================
    GameObject textObj = new GameObject("NoticeText", typeof(RectTransform), typeof(TextMeshProUGUI));
    textObj.transform.SetParent(bubbleObj.transform, false);
    RectTransform textRect = textObj.GetComponent<RectTransform>();
    textRect.anchorMin = Vector2.zero;
    textRect.anchorMax = Vector2.one;
    textRect.offsetMin = new Vector2(60, 80); // Left padding: 60, Bottom padding: 80 
    textRect.offsetMax = new Vector2(-60, -25); // Right padding: -60, Top padding: -25

    TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
    challengeNoticeText = tmp;
    tmp.text = "若要游玩自由模式和解鎖下一個游戲，\n你必須完成挑戰模式，\n並達到90%正確率，或游玩挑戰模式3次。";

    TextMeshProUGUI sampleTmp = modeButtonPrefab != null ? modeButtonPrefab.GetComponentInChildren<TextMeshProUGUI>() : null;
    if (sampleTmp != null && sampleTmp.font != null)
    {
      tmp.font = sampleTmp.font;
      // Use clean material with underlay and outline stripped to eliminate the dark background effect
      Material cleanMat = new Material(sampleTmp.font.material);
      cleanMat.shaderKeywords = new string[0];
      cleanMat.DisableKeyword("UNDERLAY_ON");
      cleanMat.DisableKeyword("UNDERLAY_INNER");
      cleanMat.DisableKeyword("OUTLINE_ON");
      cleanMat.SetFloat("_OutlineWidth", 0f);
      cleanMat.SetFloat("_UnderlayDilate", 0f);
      cleanMat.SetFloat("_UnderlaySoftness", 0f);
      cleanMat.SetFloat("_UnderlayOffsetX", 0f);
      cleanMat.SetFloat("_UnderlayOffsetY", 0f);
      cleanMat.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0f));
      tmp.fontMaterial = cleanMat;
    }
    tmp.outlineWidth = 0f;
    tmp.fontStyle = FontStyles.Bold;
    tmp.enableAutoSizing = true;
    tmp.fontSizeMin = 36f;
    tmp.fontSizeMax = 50f;
    tmp.fontSize = 46f;
    tmp.lineSpacing = 20f;
    tmp.alignment = TextAlignmentOptions.Center;
    tmp.color = new Color(0.12f, 0.09f, 0.20f, 1f); // Crisp high-contrast deep purple-black
    tmp.textWrappingMode = TextWrappingModes.Normal;

    // 6. Close (X) button positioned completely OUTSIDE the bubble box (no overlap)
    GameObject closeBtnObj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
    closeBtnObj.transform.SetParent(bubbleObj.transform, false);
    RectTransform closeRect = closeBtnObj.GetComponent<RectTransform>();
    closeRect.anchorMin = new Vector2(1f, 1f);
    closeRect.anchorMax = new Vector2(1f, 1f);
    closeRect.pivot = new Vector2(0f, 0f);
    closeRect.anchoredPosition = new Vector2(16, 16);
    closeRect.sizeDelta = new Vector2(58, 58);

    Sprite circleSprite = Resources.Load<Sprite>("common/Circle");
    if (circleSprite == null)
    {
      Sprite[] cSprites = Resources.LoadAll<Sprite>("common/Circle");
      if (cSprites != null && cSprites.Length > 0) circleSprite = cSprites[0];
    }

    Sprite closeSprite = Resources.Load<Sprite>("common/Close");
    if (closeSprite == null)
    {
      Sprite[] xSprites = Resources.LoadAll<Sprite>("common/Close");
      if (xSprites != null && xSprites.Length > 0) closeSprite = xSprites[0];
    }

    Image closeBgImg = closeBtnObj.GetComponent<Image>();
    if (circleSprite != null)
    {
      closeBgImg.sprite = circleSprite;
    }
    closeBgImg.color = new Color(0.92f, 0.26f, 0.26f, 1f);

    // Child icon for the white 'X'
    GameObject closeIconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
    closeIconObj.transform.SetParent(closeBtnObj.transform, false);
    RectTransform closeIconRect = closeIconObj.GetComponent<RectTransform>();
    closeIconRect.anchorMin = new Vector2(0.5f, 0.5f);
    closeIconRect.anchorMax = new Vector2(0.5f, 0.5f);
    closeIconRect.pivot = new Vector2(0.5f, 0.5f);
    closeIconRect.anchoredPosition = Vector2.zero;
    closeIconRect.sizeDelta = new Vector2(28, 28);

    Image closeIconImg = closeIconObj.GetComponent<Image>();
    if (closeSprite != null)
    {
      closeIconImg.sprite = closeSprite;
      closeIconImg.color = Color.white;
      closeIconImg.preserveAspect = true;
      closeIconImg.raycastTarget = false;
    }

    Button closeBtn = closeBtnObj.GetComponent<Button>();
    ColorBlock cb = closeBtn.colors;
    cb.normalColor = new Color(0.92f, 0.26f, 0.26f, 1f);
    cb.highlightedColor = new Color(1.0f, 0.38f, 0.38f, 1f);
    cb.pressedColor = new Color(0.75f, 0.18f, 0.18f, 1f);
    cb.selectedColor = cb.normalColor;
    closeBtn.colors = cb;

    challengeNoticeCloseBtn = closeBtn;
  }

  private void ShowStars(GameObject button, string scene, int levelIndex)
  {
    string starsData = guest[$"{scene}_stars"];
    if (string.IsNullOrEmpty(starsData)) return;

    string[] stars = starsData.Split(',');
    if (stars.Length <= levelIndex)
    {
      Debug.LogWarning($"Stars data for {scene} is missing or incomplete.");
      return;
    }

    Transform starsDisplay = button.transform.GetChild(2);
    starsDisplay.gameObject.SetActive(true);

    float rating = 0f;
    float.TryParse(stars[levelIndex], NumberStyles.Float, CultureInfo.InvariantCulture, out rating);

    Sprite fullStar = Resources.Load<Sprite>("common/star-icon");
    Sprite halfStar = Resources.Load<Sprite>("common/star-half-yellow-icon");
    Sprite emptyStar = Resources.Load<Sprite>("common/star-line-yellow-icon");

    if (fullStar != null && halfStar != null && emptyStar != null)
    {
      // Hide the legacy single star background & text
      Image baseImg = starsDisplay.GetComponent<Image>();
      if (baseImg != null) baseImg.enabled = false;
      if (starsDisplay.childCount > 0)
      {
        Transform textChild = starsDisplay.Find("Star_Num") ?? starsDisplay.GetChild(0);
        if (textChild != null) textChild.gameObject.SetActive(false);
      }

      Transform fiveStars = starsDisplay.Find("FiveStars");
      if (fiveStars == null)
      {
        GameObject fiveStarsGo = new GameObject("FiveStars", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        fiveStars = fiveStarsGo.transform;
        fiveStars.SetParent(starsDisplay, false);

        RectTransform rt = fiveStarsGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1, 0.5f);
        rt.anchorMax = new Vector2(1, 0.5f);
        rt.pivot = new Vector2(1, 0.5f);
        rt.anchoredPosition = new Vector2(-80, 0);
        rt.sizeDelta = new Vector2(145, 26);

        HorizontalLayoutGroup hlg = fiveStarsGo.GetComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleRight;
        hlg.spacing = 2f;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        for (int i = 0; i < 5; i++)
        {
          GameObject starObj = new GameObject($"Star_{i + 1}", typeof(RectTransform), typeof(Image));
          starObj.transform.SetParent(fiveStars, false);
          RectTransform srt = starObj.GetComponent<RectTransform>();
          srt.sizeDelta = new Vector2(40, 40);
          Image sImg = starObj.GetComponent<Image>();
          sImg.preserveAspect = true;
        }
      }

      int fullCount = Mathf.FloorToInt(rating);
      bool hasHalf = (rating - fullCount) >= 0.5f;

      for (int i = 0; i < 5; i++)
      {
        Image sImg = fiveStars.GetChild(i).GetComponent<Image>();
        if (i < fullCount) sImg.sprite = fullStar;
        else if (i == fullCount && hasHalf) sImg.sprite = halfStar;
        else sImg.sprite = emptyStar;
      }
    }
    else
    {
      starsDisplay.GetChild(0).GetComponent<TextMeshProUGUI>().text = stars[levelIndex];
    }
  }

  IEnumerator PositionPanel(RectTransform btnRect, float targetPos)
  {
    // yield return new WaitForSeconds(0.25f); // Wait for animation to finish

    float elapsedTime = 0f;
    float duration = 0.25f;
    RectTransform contentRect = panelContent.GetComponent<RectTransform>();
    Vector2 startingPos = contentRect.anchoredPosition;
    float totalYOffset = targetPos - startingPos.y;
    float appliedYOffset = 0f;

    while (elapsedTime < duration)
    {
      float t = elapsedTime / duration;
      float currentAppliedYOffset = Mathf.Lerp(0f, totalYOffset, t);
      float frameYOffset = currentAppliedYOffset - appliedYOffset;
      contentRect.anchoredPosition += new Vector2(0f, frameYOffset);
      appliedYOffset = currentAppliedYOffset;

      elapsedTime += Time.deltaTime;
      yield return null;
    }

    float remainingYOffset = totalYOffset - appliedYOffset;
    if (Mathf.Abs(remainingYOffset) > Mathf.Epsilon)
      contentRect.anchoredPosition += new Vector2(0f, remainingYOffset);

    TextMeshProUGUI btnText = btnRect.transform.GetChild(2).GetComponentInChildren<TextMeshProUGUI>();
    if (btnText != null && !btnText.text.Contains("最高"))
      btnText.text = "最高 " + btnText.text;
    TextMeshProUGUI btnText2 = btnRect.transform.GetChild(4).GetComponentInChildren<TextMeshProUGUI>();
    if (!string.IsNullOrEmpty(btnText2.text))
      btnRect.transform.GetChild(4).gameObject.SetActive(true);
  }
}