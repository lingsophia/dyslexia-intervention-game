using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Linq;
using TMPro;

public class IslandMenu : LevelBehaviour
{
  public TextMeshProUGUI header, starCount;
  public Image[] islands;
  public Animation TopBar;
  public RectTransform player, islandContainer;
  public GameObject raycastBlocker;
  public Material islandGlowMat;
  public GameObject SceneTransition;
  public Panel panel;
  private int focusedIsland = 0;
  private static PlayerJson guest => PlayerJson.Instance;
  private Vector2 playerTargetPos;

  protected override void Start()
  {
    if (!Utils.loggedIn)
    {
      LevelManager.Instance.Logout();
      return;
    }

    base.Start();
    TopBar.Play("TopBar_Open");
    header.text += " " + Utils.username;

    if (string.IsNullOrEmpty(guest["stars"])) guest["stars"] = "0";
    starCount.text = "x " + guest["stars"];

    if (LevelManager.Instance.completedStage != -1)
    {
      panel.SetText("恭喜你完成\n" + islands[LevelManager.Instance.completedStage - 1].transform.Find("Text").GetComponent<TextMeshProUGUI>().text);
      panel.HideRedBtn();
      panel.SetGreenBtn("確定", () => { panel.ClosePanel(); });
      panel.OpenPanel();
      LevelManager.Instance.completedStage = -1;
    }

    for (int i = 0; i < islands.Length; i++)
    {
      islands[i].alphaHitTestMinimumThreshold = 0.1f;

      // Set progress for each island based on level data
      ProgressCircle pc = islands[i].transform.Find("Progress").GetChild(0).GetComponent<ProgressCircle>();
      if (pc == null) continue;

      int total = 2; //  Record_RDN and Record_WR
      int completed = 0;
      foreach (var d in LevelManager.levelData[i])
      {
        string[] level = guest[d["scene"]].Split(',');
        total += level.Length;
        foreach (string l in level)
          if (int.Parse(l) > 1) completed++;
      }
      // Record_RDN and Record_WR
      int RDNStatus = int.Parse(guest["Record_RDN"].Split(',')[i]);
      int WRStatus = int.Parse(guest["Record_WR"].Split(',')[i]);
      if (RDNStatus > 1) completed++;
      if (WRStatus > 1) completed++;

      pc.SetProgress((float)completed / total);
    }

    guest.UploadLevelData();
  }

  public void IslandOnClick(int stage)
  {
    if (focusedIsland != stage)
    {
      focusedIsland = stage;
      StopAllCoroutines();
      // Move Island to front
      islands[stage - 1].transform.SetAsLastSibling();
      player.SetAsLastSibling();
      for (int i = 0; i < islands.Length; i++)
      {
        bool isFocused = i == stage - 1;
        islands[i].material = isFocused ? islandGlowMat : null;
        islands[i].transform.Find("Progress").gameObject.SetActive(isFocused);
      }

      // Pause player animation and move to target
      var ticket = islands[focusedIsland - 1].transform.Find("Progress");
      if (string.IsNullOrEmpty(guest["gameStage"])) guest["gameStage"] = "0,0,0,0";
      string islandStatus = guest["gameStage"].Split(',')[focusedIsland - 1];
      if (islandStatus != "1" && islandStatus != "2") ticket.Find("Button").GetComponentInChildren<TextMeshProUGUI>().text = "開始";

      playerTargetPos = ticket.position + new Vector3(ticket.GetComponent<RectTransform>().rect.width * 0.55f, -ticket.GetComponent<RectTransform>().rect.height / 2 - 16, 0);
      StopAllCoroutines();
      StartCoroutine(MovePlayer(playerTargetPos));

      RectTransform ImageRect = player.GetChild(0).GetComponent<RectTransform>();
      ImageRect.GetComponent<Animation>().Stop();
      ImageRect.rotation = Quaternion.identity;

      // Face player towards target
      ImageRect.localScale = new Vector3(playerTargetPos.x > player.position.x ? -1 : 1, 1, 1);
    }
  }

  public void GSNotification()
  {
    string islandStatus = guest["gameStage"].Split(',')[focusedIsland - 1];

    if (islandStatus == "1" || islandStatus == "2")
    {
      ProceedToGS();
      return;
    }

    if (islandStatus == "0")
    {
      string islandName = islands[focusedIsland - 1].transform.Find("Text").GetComponent<TextMeshProUGUI>().text;
      panel.SetText("確定選擇" + islandName + "嗎？\n需要完成這個島嶼的所有遊戲才能選擇新的島嶼。");
      panel.SetRedBtn("取消", () => panel.ClosePanel());
      panel.SetGreenBtn("確定", () =>
      {
        guest["gameStage"] = string.Join(",", guest["gameStage"].Split(',').Select(
          (s, i) => i == focusedIsland - 1 ? "1" :
            s == "0" ? "-1" : s // Lock other unlocked islands
        ));
        ProceedToGS();
        panel.ClosePanel();
      });

      panel.OpenPanel();
    }
    else
    {
      // Get index of currently unlocked island
      int unlockedIndex = guest["gameStage"].Split(',').ToList().FindIndex(s => s == "1");
      string unlockedIslandName = islands[unlockedIndex].transform.Find("Text").GetComponent<TextMeshProUGUI>().text;
      panel.SetText("需要完成\n" + unlockedIslandName + "\n的所有遊戲\n才能進入下一個島嶼！");

      panel.HideGreenBtn();
      panel.SetRedBtn("確定", () => panel.ClosePanel());
      panel.OpenPanel();
    }
  }

  private void ProceedToGS()
  {
    for (int i = 0; i < islands.Length; i++)
    {
      var textObj = islands[i].transform.Find("Text");
      if (textObj != null) textObj.gameObject.SetActive(false);
    }
    raycastBlocker.SetActive(true);
    TopBar.Play("TopBar_Close");
    // Set islands pivot to player position for zoom effect
    islandContainer.pivot = new Vector2((playerTargetPos.x - islandContainer.position.x) / islandContainer.rect.width + 0.5f, (playerTargetPos.y - islandContainer.position.y) / islandContainer.rect.height + 0.5f);
    LevelManager.Instance.stage = focusedIsland;
    StartCoroutine(Zoom());
  }

  private IEnumerator Zoom()
  {
    Vector2 orgScale = islandContainer.localScale;
    Vector2 targetScale = orgScale * 1.5f;
    for (float t = 0; t < 1f; t += Time.deltaTime / 0.75f)
    {
      islandContainer.localScale = Vector2.Lerp(orgScale, targetScale, t);
      yield return null;
    }
    islandContainer.localScale = targetScale;

    Sprite leftSprite = Resources.Load<Sprite>($"islandTransition/{focusedIsland}_Left");
    Sprite rightSprite = Resources.Load<Sprite>($"islandTransition/{focusedIsland}_Right");
    if (leftSprite != null) SceneTransition.transform.Find("Left").Find("Image").GetComponent<Image>().sprite = leftSprite;
    if (rightSprite != null) SceneTransition.transform.Find("Right").Find("Image").GetComponent<Image>().sprite = rightSprite;
    SceneTransition.SetActive(true);
    yield return new WaitForSeconds(2f);

    LevelManager.Instance.transition = true;
    LevelManager.Instance.GoToScene("Stage");
  }

  private IEnumerator MovePlayer(Vector2 targetPos)
  {
    Vector2 startPos = player.position;
    for (float t = 0; t < 1f; t += Time.deltaTime / 0.75f)
    {
      player.position = Vector2.Lerp(startPos, targetPos, t);
      yield return null;
    }
    player.transform.GetChild(0).GetComponent<Animation>().Play();
  }
}
