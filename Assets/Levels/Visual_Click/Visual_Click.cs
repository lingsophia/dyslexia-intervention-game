using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Newtonsoft.Json.Linq;
using AdaptiveIRT;
using System.Linq;

public class Visual_Click : LevelBehaviour
{
  public GameObject applePrefab, appleContainer;
  public TextMeshProUGUI currCharText, errorText;
  public Panel panel;
  public CompleteModal modal;

  private string currChar;
  private int appleCount = -1, totalAppleCount = 0, qNum = 0, totalWrongCount = 0, wrongCount = 0;
  private bool consecutiveWrong = false;
  private float charStartTime, gameStartTime;
  private AdaptiveIrtRuntimeBridge adaptiveIrt;
  private string[][] adaptiveRows;
  private string currentSymbolType;
  // Challenge/Free run as one continuous session; currentTier replaces the old per-scene level index
  private bool isFreeMode = false;
  private int currentTier = 0, tiersPerPass = 10, passCount = 1;
  // Free mode plays its content three times over in one sitting, so currentTier keeps
  // counting past the end of a pass while the difficulty repeats. Everything that sets
  // difficulty -- grid size, colour, and the L{n} in the item id -- keys off the tier
  // within the pass, never off currentTier, or a Free session would emit L11..L15 and
  // turn on the colour distractors that only belong to Challenge's second half.
  private int TierInPass => currentTier % tiersPerPass;
  // Level data => number of apples in row and column
  List<List<int>> dic = new List<List<int>>()
  {
    new List<int>{3, 3},
    new List<int>{3, 4},
    new List<int>{4, 4},
    new List<int>{4, 5},
    new List<int>{5, 5},
  };
  List<List<string>> slist = new List<List<string>> {
    new List<string> { "A", "B", "C", "D", "E" },
    new List<string> { "甲", "乙", "丙", "丁", "戊" },
    new List<string> { "1", "2", "3", "4", "5" }
  };
  List<Color> colorList = new List<Color> { Color.cyan, Color.green, Color.yellow, Color.blue, new Color(1f, 0.35f, 0.3f) };

  // Called by LevelBehaviour when insVid are done
  protected override void StartGame()
  {
    gameStartTime = Time.time;
    isFreeMode = LevelManager.Instance.isFreeMode;
    // Free mode repeats the five base tiers three times; Challenge runs the full
    // ten-tier progression once.
    tiersPerPass = isFreeMode ? 5 : 10;
    passCount = isFreeMode ? 3 : 1;
    // Randomize slist
    for (int i = 0; i < 3; i++)
    {
      int randIdx = Random.Range(0, 3);
      (slist[randIdx], slist[i]) = (slist[i], slist[randIdx]);
    }

    adaptiveIrt = AdaptiveIrtRuntimeBridge.Create(GameName, GameName, this);
    RenderApples();
    NextChar();


  }

  void RenderApples()
  {
    // Get row and column based on the current tier within this session
    int col = dic[TierInPass % 5][0];
    int row = dic[TierInPass % 5][1];

    // One target per apple in this grid. RenderApples already runs three times per
    // tier, once per symbol set, so multiplying by 3 counted every target three times
    // and made the accuracy denominator 3x too large.
    totalAppleCount += col * row;
    // Save cumulative session data
    SetBackendData(new JObject {
      { "completed", false },
      { "maxScore", totalAppleCount },
    });

    // Calculate positions, based on container size => so all apples are visible
    RectTransform containerRect = appleContainer.GetComponent<RectTransform>();

    // Set apple size so they will never overlap
    Vector2 appleSize = new Vector2(
      containerRect.rect.width / (col + 1),
      containerRect.rect.height / (row + 1)
    );
    applePrefab.GetComponent<RectTransform>().sizeDelta = appleSize;

    Vector2 spacing = new Vector2(containerRect.rect.width / col, containerRect.rect.height / row);

    // Generate randomized symbols and colors for apples and randomize their positions
    List<string> selectedSymbols = new List<string>();
    List<Color> selectedColors = new List<Color>();
    for (int i = 0; i < row; i++)
    {
      selectedSymbols.AddRange(slist[qNum].GetRange(0, col));
      selectedColors.AddRange(colorList.GetRange(0, col));
    }
    currentSymbolType = GetSymbolType(slist[qNum][0]);
    adaptiveRows = Enumerable.Range(0, row)
      .SelectMany(_ => slist[qNum].GetRange(0, col))
      .Select(symbol => new[] { symbol })
      .ToArray();
    for (int i = selectedSymbols.Count - 1; i > 0; i--)
    {
      int randomIndex = Random.Range(0, i + 1);
      (selectedSymbols[randomIndex], selectedSymbols[i]) = (selectedSymbols[i], selectedSymbols[randomIndex]);
    }
    for (int i = selectedColors.Count - 1; i > 0; i--)
    {
      int randomIndex = Random.Range(0, i + 1);
      (selectedColors[randomIndex], selectedColors[i]) = (selectedColors[i], selectedColors[randomIndex]);
    }

    // Render and position apples
    for (int i = 0; i < col; i++)
      for (int j = 0; j < row; j++)
      {
        GameObject apple = Instantiate(applePrefab, appleContainer.transform);
        TextMeshProUGUI text = apple.GetComponentInChildren<TextMeshProUGUI>();
        text.text = selectedSymbols[i + j * col];

        // Set color for harder tiers
        apple.GetComponent<UnityEngine.UI.Image>().color = TierInPass > 4 ? selectedColors[i + j * col] : colorList[2];

        apple.GetComponent<RectTransform>().anchorMin = new Vector2(0, 1);
        apple.GetComponent<RectTransform>().anchorMax = new Vector2(0, 1);

        apple.GetComponent<RectTransform>().anchoredPosition = new Vector2(spacing.x * (i + 0.5f), -spacing.y * (j + 0.5f));

        // This is to prevent i and j being captured by the listener, which causes all buttons to return the same position
        int row_pos = i;
        int col_pos = j;
        // Set button listener => get symbol when clicked
        apple.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() => ClickApple(apple, text.text, new Vector2(col_pos, row_pos)));
      }
  }
  void ClickApple(GameObject apple, string symbol, Vector2 pos)
  {
    bool firstAttempt = !consecutiveWrong;
    if (adaptiveIrt != null)
      adaptiveIrt.RecordAttempt(
        BuildAdaptiveItemId(new[] { currChar }),
        symbol == currChar ? 1 : -1,
        Time.time - charStartTime,
        firstAttempt,
        wrongCount + 1,
        GameName);
    AddBackendResult(new JObject
    {
      { "userChoice", symbol },
      { "correctChoice", currChar },
      { "pos", $"({pos.x},{pos.y})" },
      { "time", Time.time - charStartTime },
      { "score", symbol == currChar ? 1 : 0 }
    }, symbol == currChar);

    StartCoroutine(PlayHandAnimation(apple));
    if (symbol != currChar)
    {
      apple.transform.GetChild(1).Find("Image_W").gameObject.SetActive(true);
      if (!consecutiveWrong) totalWrongCount += 1;
      consecutiveWrong = true;
      wrongCount += 1;
      errorText.text = "答錯 " + totalWrongCount.ToString() + " 次\n";

      if ((wrongCount % (dic[TierInPass % 5][0] + 2)) == 0)
      {
        panel.ResetPanel();
        panel.SetText("看來你的狀態不太好，\n你可以之後再試這關。\n\n要離開嗎？");
        panel.OpenPanel();
      }

      return;
    }
    consecutiveWrong = false;
    apple.transform.GetChild(1).Find("Image_C").gameObject.SetActive(true);
    apple.GetComponent<UnityEngine.UI.Button>().onClick.RemoveAllListeners();

    apple.GetComponent<FadeDestroy>().Destroy();
    wrongCount = 0;

    NextChar();
  }

  IEnumerator PlayHandAnimation(GameObject apple)
  {
    for (int frame = 0; frame < 4; frame++)
    {
      if (frame > 0) apple.transform.GetChild(1).Find("Hand" + frame).gameObject.SetActive(false);
      if (frame < 3) apple.transform.GetChild(1).Find("Hand" + (frame + 1)).gameObject.SetActive(true);
      else
      {
        apple.transform.GetChild(1).Find("Image_C").gameObject.SetActive(false);
        apple.transform.GetChild(1).Find("Image_W").gameObject.SetActive(false);
      }
      yield return new WaitForSeconds(0.1f);
    }
  }

  void NextChar()
  {
    charStartTime = Time.time;
    appleCount += 1;
    if (appleCount >= dic[TierInPass % 5][0] * dic[TierInPass % 5][1])
    {
      NextQuestion();
      return;
    }

    currChar = adaptiveRows[appleCount][0];
    if (adaptiveIrt != null)
      adaptiveIrt.ApplyToRows(
        GameName,
        TierInPass + 1,
        0,
        1,
        new[] { new[] { currChar } },
        BuildAdaptiveItemId,
        GameName);
    currCharText.text = currChar;
  }

  void NextQuestion()
  {
    appleCount = -1;
    qNum += 1;
    if (qNum >= 3)
    {
      qNum = 0;
      currentTier += 1;
      if (currentTier >= tiersPerPass * passCount)
      {
        float totalTime = Time.time - gameStartTime;
        modal.ShowText((totalAppleCount - totalWrongCount) / (float)totalAppleCount, totalTime);

        // Send data to backend; Free mode sessions don't unlock next level/game progress
        SetBackendData(new JObject {
          { "completed", true },
          { "totalTime", totalTime },
          { "totalScore", totalAppleCount-totalWrongCount },
        });
        SendBackendData(!isFreeMode);
        return;
      }
    }

    // Render new apples for the current qNum/tier
    RenderApples();
    NextChar();
  }

  private string BuildAdaptiveItemId(string[] row)
  {
    if (row == null || row.Length == 0) return "";
    return $"{GameName}::L{TierInPass + 1}::{currentSymbolType}::{row[0]}";
  }

  private string GetSymbolType(string symbol)
  {
    if (string.IsNullOrEmpty(symbol)) return "";
    char value = symbol[0];
    if (char.IsDigit(value)) return "Number";
    if (value <= 127 && char.IsLetter(value)) return "English";
    return "Chinese";
  }
}
