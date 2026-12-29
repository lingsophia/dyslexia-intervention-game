using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Newtonsoft.Json.Linq;

public class WM_Auditory : LevelBehaviour
{
  public GameObject platePrefab, itemPrefab;
  public TextMeshProUGUI qNumText;
  public Transform plateContainer;
  public RectTransform itemContainer;
  public Panel panel;
  public CompleteModal modal;

  private int wrongCount = 0, totalWrongCount = 0, skipCount = 0, consecutiveSkip = 0, totalSkipCount = 0, replayCount = 0, qNum = 0, currentPlate = 0;
  private float lastClickTime;
  private List<RectTransform> itemRects = new List<RectTransform>();
  private List<RectTransform> clickableRects = new List<RectTransform>();
  private List<GameObject> plateList;
  private bool isFirstAttempt = true;
  // Level Settings
  private List<List<string>> allItemList = new List<List<string>>
  {
    new List<string> { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10" },
    new List<string> { "A", "B", "C", "D", "E", "M", "N", "O", "P", "Q" },
    new List<string> { "魚", "蝦", "蟹", "豬", "羊", "牛", "鴨", "雞", "鵝", "鴿" }
  };
  private List<string> itemList;
  private List<string> qList = new List<string> { }; // To store the current question list
  protected override void StartGame()
  {
    // Determine itemList based on level
    if (LevelManager.Instance.level < 2) // Level 1, 2
      itemList = allItemList[LevelManager.Instance.level];
    else if (LevelManager.Instance.level == 2) // Level 3
    {
      itemList = new List<string>(allItemList[0].GetRange(0, 5));
      itemList.AddRange(allItemList[1].GetRange(5, 5));
    }
    else // Level 4+
      itemList = allItemList[2];

    InitItems();
    SpawnPlates();

    // Save initial level data
    SetBackendData(new JObject {
      { "completed", false },
      { "maxScore", 84 },
    });
  }

  private void SpawnPlates()
  {
    qNumText.text = $"{Mathf.FloorToInt(qNum / 2) + 3} 碟食物 (第 {(qNum % 2) + 1} 次)";

    // Clear all existing plates
    foreach (Transform child in plateContainer.GetChild(0))
      Destroy(child.gameObject);

    foreach (Transform child in plateContainer.GetChild(1))
      Destroy(child.gameObject);

    // Generate ans list and plate
    List<string> items = new List<string>(itemList);
    qList.Clear();
    plateList = new List<GameObject>();
    for (int i = 0; i < Mathf.FloorToInt(qNum / 2) + 3; i++)
    {
      GameObject plate = Instantiate(platePrefab);
      if (i < 5) plate.transform.SetParent(plateContainer.GetChild(0), false);
      else plate.transform.SetParent(plateContainer.GetChild(1), false);
      plateList.Add(plate);

      plate.GetComponent<Image>().color = new Color(0.3f, 0.5f, 1f); // Blue

      int randIdx = Random.Range(0, items.Count);
      qList.Add(items[randIdx]);
      items.RemoveAt(randIdx);
    }
    currentPlate = 0;
    Debug.Log("Plate Order: " + string.Join(", ", qList));

    StartCoroutine(PlayAudios());
  }

  // Only run once at start as all q in the same level have the same items
  private void InitItems()
  {
    // Load item sprites
    List<Sprite> itemSprites = new List<Sprite>();
    for (int i = 0; i < 4; i++)
      itemSprites.Add(Resources.Load<Sprite>("WM_Auditory/Food_" + i));

    foreach (string itemName in itemList)
    {
      GameObject item = Instantiate(itemPrefab);
      item.transform.SetParent(itemContainer, false);
      item.GetComponent<Image>().sprite = itemSprites[LevelManager.Instance.level];

      // Customize item appearance based on level
      if (LevelManager.Instance.level == 2)
      {
        if (itemList.IndexOf(itemName) < 5)
          item.GetComponent<Image>().sprite = itemSprites[0];
        else
          item.GetComponent<Image>().sprite = itemSprites[1];

        item.GetComponentInChildren<TextMeshProUGUI>().text = itemName;
      }
      else if (LevelManager.Instance.level == 3)
      {
        // Level 4 uses animal images instead of text
        Transform itemText = item.transform.Find("Text_BG");
        itemText.GetComponent<Image>().color = new Color(0, 0, 0, 0); // Make bg transparent
        itemText.Find("Animal").GetComponent<Image>().sprite = Resources.Load<Sprite>("WM_Auditory/Animal/" + itemName);
        itemText.Find("Animal").GetComponent<Image>().color = Color.white;
      }
      else
        item.GetComponentInChildren<TextMeshProUGUI>().text = itemName;

      item.GetComponent<Button>().onClick.AddListener(() => OnItemClick(itemName));
      item.GetComponent<Button>().interactable = false; // Disable until audio finished

      item.GetComponent<RectTransform>().anchorMin = new Vector2(0, 1);
      item.GetComponent<RectTransform>().anchorMax = new Vector2(0, 1);
      itemRects.Add(item.GetComponent<RectTransform>());
    }
    PositionItems();
  }

  private void PositionItems()
  {
    float x = itemContainer.rect.width / 6; // col = 5
    float y = itemContainer.rect.height * 0.5f / 3; // row = 2, +1 for spacing
    float startY = itemContainer.rect.height * 0.5f;

    for (int i = 0; i < 5; i++)
      for (int j = 0; j < 2; j++)
        itemRects[i + j * 5].anchoredPosition = new Vector2((i + 1) * x, -startY - (j + 1) * y);
  }

  private void OnItemClick(string itemName)
  {
    RectTransform itemRect = itemRects[itemList.IndexOf(itemName)];
    // Turn off all item buttons to prevent multiple clicks during animation
    foreach (RectTransform itemR in clickableRects)
    {
      itemR.GetComponent<Button>().interactable = false;
      itemR.GetComponent<Image>().color = Color.lightGray;
    }

    // Move item to plate
    Vector2 to = plateList[currentPlate].transform.position;
    to = new Vector2(to.x, to.y + 50); // Adjust for on top of plate
    Vector2 from = itemRect.anchoredPosition;
    StartCoroutine(MoveItemToPlate(itemRect.transform, from, to, itemName != qList[currentPlate], currentPlate == plateList.Count - 1));

    AddBackendResult(new JObject
    {
      { "userChoice", itemName },
      { "correctChoice", qList[currentPlate] },
      { "time", Time.time - lastClickTime },
      { "score", isFirstAttempt && itemName == qList[currentPlate] ? 1 : 0 },
      { "pos", currentPlate },
      { "seqNum", $"{(qNum / 2) + 3}.{(qNum % 2) + 1}" },
      { "replayCount", replayCount }
    });
    lastClickTime = Time.time;

    // Update plate color
    if (itemName == qList[currentPlate])
    {
      clickableRects.Remove(itemRect);
      itemRect.GetComponent<Image>().color = Color.white;

      plateList[currentPlate].GetComponent<Image>().color = new Color(0.5f, 1f, 0.5f); // Green
      currentPlate++;
      isFirstAttempt = true;
    }
    else
    {
      plateList[currentPlate].GetComponent<Image>().color = new Color(1f, 0.25f, 0.35f); // Red
      wrongCount++;
      totalWrongCount++;
      isFirstAttempt = false;

      if (wrongCount >= (plateList.Count + 1) / 2)
      {
        StopAllCoroutines();

        // Reset panel so no duplicate listeners (Even tho its handled in Panel.cs, just to be safe)
        panel.ResetPanel();
        panel.DisableBG();
        panel.SetGreenBtn("重試", () =>
        {
          PositionItems();
          currentPlate = 0;
          replayCount++;

          // Reset plate colors
          foreach (GameObject plate in plateList)
            plate.GetComponent<Image>().color = new Color(0.3f, 0.5f, 1f); // Blue

          StartCoroutine(PlayAudios());
        });
        if (replayCount > 0)
        {
          panel.SetRedBtn("跳過", () =>
          {
            skipCount++;
            consecutiveSkip++;
            totalSkipCount++;
            replayCount = 0;

            if (skipCount >= 2) CalResult(true);
            else NextQuestion(true);
          });
        }
        else panel.HideRedBtn();

        panel.SetText("你答錯太多次了，\n要重玩嗎？");
        panel.OpenPanel();
        wrongCount = 0;
      }
    }

    if (currentPlate >= plateList.Count)
    {
      skipCount = 0;
      replayCount = 0;
      consecutiveSkip = 0;
      NextQuestion();
    }
  }


  private void NextQuestion(bool skipped = false)
  {
    if ((qNum + 1) / 2 != qNum / 2) skipCount = 0;
    qNum++;
    if (qNum >= 14) CalResult(false);
    else
    {
      // Disable item buttons
      foreach (RectTransform itemR in itemRects)
        itemR.GetComponent<Button>().interactable = false;

      float delay = skipped ? 0f : 2f;
      Invoke("SpawnPlates", delay);
      Invoke("PositionItems", delay);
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
    });
    SendBackendData();
  }


  private IEnumerator MoveItemToPlate(Transform itemRect, Vector2 from, Vector2 to, bool isWrong, bool isEnd = false)
  {
    Vector2 originalPos = itemRect.position;
    for (float t = 0; t < 1f; t += Time.deltaTime / 0.5f)
    {
      itemRect.position = Vector2.Lerp(originalPos, to, t);
      yield return null;
    }
    itemRect.position = to;

    // If wrong, return item to original position
    if (isWrong)
    {
      Vector2 newPos = itemRect.GetComponent<RectTransform>().anchoredPosition;
      for (float t = 0; t < 1f; t += Time.deltaTime / 0.25f)
      {
        itemRect.GetComponent<RectTransform>().anchoredPosition = Vector2.Lerp(newPos, from, t);
        yield return null;
      }
      itemRect.GetComponent<RectTransform>().anchoredPosition = from;
    }

    // Re-enable items
    if (!isEnd || isWrong)
      foreach (RectTransform itemR in clickableRects)
      {
        itemR.GetComponent<Button>().interactable = true;
        itemR.GetComponent<Image>().color = Color.white;
      }
  }

  private IEnumerator PlayAudios()
  {
    clickableRects.Clear();
    clickableRects.AddRange(itemRects);

    // Disable item buttons during audio
    foreach (RectTransform itemR in itemRects)
    {
      itemR.GetComponent<Button>().interactable = false;
      itemR.GetComponent<Image>().color = Color.lightGray;
    }

    yield return new WaitForSeconds(1f);
    for (int i = 0; i < plateList.Count; i++)
    {
      // Play audio for each plate
      plateContainer.GetComponent<AudioSource>().clip = Resources.Load<AudioClip>("WM_Auditory/Audio/" + qList[i]);
      plateContainer.GetComponent<AudioSource>().Play();
      yield return new WaitForSeconds(plateContainer.GetComponent<AudioSource>().clip.length + 0.5f);
    }

    // Enable item buttons after audio
    foreach (RectTransform itemRect in itemRects)
    {
      itemRect.GetComponent<Button>().interactable = true;
      itemRect.GetComponent<Image>().color = Color.white;
    }
    lastClickTime = Time.time;
  }
}
