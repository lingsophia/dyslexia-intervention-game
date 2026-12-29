using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Newtonsoft.Json.Linq;
using UnityEngine.UI;

public class WM_Visual : LevelBehaviour
{
  public GameObject holes, holePrefab;
  public Panel panel;
  public CompleteModal modal;
  public TextMeshProUGUI MoleNumText;

  private int qNum = 0, correctCount = 0, wrongCount = 0, totalWrongCount = 0, skipCount = 0, totalSkipCount = 0, replayCount = 0;
  private bool allowInput = false;
  private List<int> order = new List<int>();
  private Dictionary<int, int> distractPos = new Dictionary<int, int>();
  // Answer Data
  private float lastClickTime = 0f;

  // Level Settings
  List<float> showInterval = new List<float> { 0.5f, 1.5f, 0.5f, 1.5f, 0.5f };
  List<bool> distract = new List<bool> { false, false, true, true, false };

  private bool isFreeMode => LevelManager.Instance != null && LevelManager.Instance.isFreeMode;
  private int lvl => isFreeMode ? 4 : (qNum < 7 ? (qNum < 2 ? 1 : 0) : (qNum == 7 ? 3 : 2));
  private static readonly int[] ChallengeMoles = { 3, 3, 4, 4, 5, 5, 6, 4, 5, 5, 6, 6, 7, 8 };
  private int moleCount => isFreeMode ? (qNum / 2) + 3 : ChallengeMoles[Mathf.Clamp(qNum, 0, 13)];

  protected override void StartGame()
  {
    RenderHoles();
    NextOrder();

    // Save initial level data
    SetBackendData(new JObject {
      { "completed", false },
      { "maxScore", 14 },
      { "mode", isFreeMode ? "free" : "challenge" }
    });
  }

  void RenderHoles()
  {
    // Get row and column based on level
    int levelIndex = LevelManager.Instance.level;

    // Calculate positions, based on container size => so all holes are visible
    RectTransform containerRect = holes.GetComponent<RectTransform>();
    float startY = containerRect.rect.height * 0.15f;
    float x = containerRect.rect.width / 4;
    float y = containerRect.rect.height * 0.85f / 3.5f;

    for (int i = 1; i <= 3; i++)
    {
      for (int j = 1; j <= 3; j++)
      {
        GameObject hole = Instantiate(holePrefab, holes.transform);
        hole.GetComponent<RectTransform>().anchorMin = new Vector2(0, 1);
        hole.GetComponent<RectTransform>().anchorMax = new Vector2(0, 1);

        Vector3 pos = new Vector3(j * x, -startY - i * y, 0);
        hole.GetComponent<RectTransform>().anchoredPosition = new Vector2(j * x, -startY - i * y);

        // Add click listener
        int holeIndex = j - 1 + (i - 1) * 3;
        hole.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() => { OnClick(hole, holeIndex); });
      }
    }
  }

  void NextOrder()
  {
    MoleNumText.text = isFreeMode ? $"{moleCount}隻地鼠 (第 {(qNum % 2) + 1} 次)" : $"{moleCount}隻地鼠 (第 {qNum + 1}/14 題)";
    correctCount = 0;
    order.Clear();
    allowInput = false;
    // Generate random order of holes to show
    List<int> holesList = new List<int>() { 0, 1, 2, 3, 4, 5, 6, 7, 8 };

    // Number of holes to show increases with level
    for (int i = 0; i < moleCount; i++)
    {
      int randIdx = Random.Range(0, holesList.Count);
      order.Add(holesList[randIdx]);
      holesList.RemoveAt(randIdx);
    }

    List<int> distractList = new List<int>(order);
    // Remove last hole as there should not be distractor at the end
    distractList.RemoveAt(distractList.Count - 1);
    if (distract[lvl])
    {
      distractPos.Clear();
      // Add 1 to qNum / 4 distractors 
      // so a level at most has 4 distractors (qNum max = 13)
      for (int i = 0; i < Random.Range(1, Mathf.Max(qNum / 3, 1)); i++)
      {
        if (distractList.Count == 0) break;
        int randIdx = Random.Range(0, distractList.Count);
        distractPos.Add(distractList[randIdx], Random.Range(0, 9));
        distractList.RemoveAt(randIdx);
      }
    }


    if (qNum <= 4)
    {
      // Set number for moles based on order
      for (int i = 0; i < 9; i++)
        holes.transform.GetChild(i).transform.Find("Mole").GetChild(0).GetComponent<TextMeshProUGUI>().text = "";

      if (qNum < 2)
        for (int i = 0; i < order.Count; i++)
          holes.transform.GetChild(order[i]).transform.Find("Mole").GetChild(0).GetComponent<TextMeshProUGUI>().text = (lvl == 4 ? order.Count - i : i + 1).ToString();
    }

    // Store order and distractor positions in answer string
    var distractPosDict = new List<Dictionary<string, int>>();
    foreach (var kvp in distractPos)
      distractPosDict.Add(new Dictionary<string, int> { { "afterMole", kvp.Key }, { "pos", kvp.Value } });

    // Show Order in Debug for testing
    Debug.Log("Mole Order: " + string.Join(",", order));

    // Show the order to the player
    StartCoroutine(MoleOrderAnim());
  }

  IEnumerator MoleOrderAnim()
  {
    yield return new WaitForSeconds(1.1f); // Wait for all animation to complete before showing order

    for (int i = 0; i < holes.transform.childCount; i++)
      holes.transform.GetChild(i).Find("Mole").GetChild(0).gameObject.SetActive(true);

    // Hide all moles before showing order
    for (int i = 0; i < holes.transform.childCount; i++)
    {
      holes.transform.GetChild(i).Find("Mole").gameObject.SetActive(false);
      // Disable all buttons
      holes.transform.GetChild(i).GetComponent<UnityEngine.UI.Button>().interactable = false;
    }

    yield return new WaitForSeconds(1);
    // Show moles in order
    List<int> displayOrder = new List<int>(order);
    // Reverse order for level 5
    if (lvl == 4)
      displayOrder.Reverse();

    foreach (int idx in displayOrder)
    {
      GameObject hole = holes.transform.GetChild(idx).gameObject;
      hole.transform.Find("Mole").gameObject.SetActive(true);
      yield return new WaitForSeconds(0.75f);
      hole.transform.Find("Mole").gameObject.SetActive(false);
      // Different intervals based on level
      yield return new WaitForSeconds(showInterval[lvl]);

      // Show distractor if applicable
      if (distractPos.ContainsKey(idx))
      {
        holes.transform.GetChild(distractPos[idx]).Find("Rabbit").gameObject.SetActive(true);
        yield return new WaitForSeconds(0.75f);
        holes.transform.GetChild(distractPos[idx]).Find("Rabbit").gameObject.SetActive(false);
        yield return new WaitForSeconds(showInterval[lvl]);
      }
    }

    // Show all moles for user to click
    for (int i = 0; i < holes.transform.childCount; i++)
    {
      holes.transform.GetChild(i).Find("Mole").GetChild(0).gameObject.SetActive(false);
      holes.transform.GetChild(i).Find("Mole").gameObject.SetActive(true);
      holes.transform.GetChild(i).GetComponent<UnityEngine.UI.Button>().interactable = true;
    }

    allowInput = true;
    // Set initial last click time
    lastClickTime = Time.time;
  }

  void OnClick(GameObject hole, int idx)
  {
    if (!allowInput) return;
    // Disable button to prevent multiple clicks
    hole.GetComponent<UnityEngine.UI.Button>().interactable = false;

    if (correctCount >= order.Count) return; // Prevent clicking after already getting all correct

    AddBackendResult(new JObject
    {
      { "userChoice", idx },
      { "correctChoice", order[correctCount] },
      { "time", Time.time - lastClickTime },
      { "score", idx == order[correctCount] ? 1 : 0 },
      { "pos", correctCount },
      { "seqNum", $"{(qNum / 2) + 3}.{(qNum % 2) + 1}" },
      { "replayCount", replayCount },
      { "distract", distractPos.Count }
    }, false);

    // Play hammer animation
    hole.transform.Find("Hammer").gameObject.SetActive(true);
    hole.transform.Find("Hammer").GetComponent<Animation>().Play();
    hole.transform.Find("Hammer").GetComponent<FadeDestroy>().FadeOut(0.4f, 0.6f);
    if (idx != order[correctCount])
    {
      // Wrong hole clicked
      hole.transform.Find("Image_W").gameObject.SetActive(true);
      hole.transform.Find("Image_W").GetComponent<FadeDestroy>().FadeOut();
      StartCoroutine(ReAllowInteractable(hole)); // Re-allow interactable after 1 sec
      wrongCount += 1;
      totalWrongCount += 1;

      // If user get more than half wrong in a row, replay order
      if (wrongCount >= (float)order.Count / 2)
      {
        // Reset panel so no duplicate listeners (Even tho its handled in Panel.cs, just to be safe)
        panel.ResetPanel();
        panel.DisableBG();
        panel.SetGreenBtn("重試", () =>
        {
          StopAllCoroutines();
          StartCoroutine(MoleOrderAnim());
          replayCount++;
        });
        if (replayCount > 0)
        {
          panel.SetRedBtn("跳過", () =>
          {
            skipCount += 1;
            totalSkipCount += 1;
            replayCount = 0;

            if (skipCount >= 2) CalResult(true);
            else NextQuestion();
          });
        }
        else panel.HideRedBtn();

        panel.SetText("你答錯太多次了，\n要重玩嗎？");
        panel.OpenPanel();
        allowInput = false;
        wrongCount = 0;
        correctCount = 0;
      }
      return;
    }

    hole.transform.Find("Mole").GetChild(0).gameObject.SetActive(true);

    lastClickTime = Time.time;
    correctCount += 1;

    // Correct hole clicked
    hole.transform.Find("Image_C").gameObject.SetActive(true);
    hole.transform.Find("Image_C").GetComponent<FadeDestroy>().FadeOut();
    hole.transform.Find("Mole").GetComponent<FadeDestroy>().FadeOut();

    if (correctCount >= order.Count)
    {
      skipCount = 0;
      replayCount = 0;
      Invoke("NextQuestion", 1.2f);
    }
  }

  IEnumerator ReAllowInteractable(GameObject hole)
  {
    yield return new WaitForSeconds(1);
    hole.GetComponent<UnityEngine.UI.Button>().interactable = true;
  }

  void NextQuestion()
  {
    allowInput = false;
    wrongCount = 0;
    if (isFreeMode) RecordFreeModeQuestion();

    qNum += 1;
    if (qNum >= 14)
      CalResult(false);
    else
    {
      if (qNum == 7 || qNum % 2 == 0) skipCount = 0;
      // Next question
      NextOrder();
    }
  }

  private void CalResult(bool failed)
  {
    float totalTime = Time.time - levelStartTime;
    modal.ShowText((qNum - totalSkipCount + 1) / 14f);

    SetBackendData(new JObject {
      { "completed", !failed },
      { "totalTime", totalTime },
      { "totalScore", qNum - totalSkipCount + 1 },
      { "mode", isFreeMode ? "free" : "challenge" }
    });
    SendBackendData(!isFreeMode);
  }
}
