using UnityEngine;
using UnityEngine.Video;
using System.Collections.Generic;
public class InsVideo : MonoBehaviour
{
  public VideoClip[] insVid;
  public VideoPlayer videoPlayer;
  public GameObject skipBtn;

  private int vidIndex = 0;

  private static PlayerJson guest => PlayerJson.Instance;

  void Start()
  {
    if (LevelManager.Instance != null)
    {
      string insVidStr = guest["insVid"];
      int insVidCount = 0;
      Dictionary<string, string> levelData = LevelManager.Instance.GetLevelData();
      if (!string.IsNullOrEmpty(insVidStr) && levelData["levelID"] != null)
        insVidCount = int.Parse(insVidStr.Split(',')[int.Parse(levelData["levelID"])]);

      int level = LevelManager.Instance.level;
      if (level < 0) level = -level - 1;

      vidIndex = (LevelManager.Instance.isFreeMode && levelData["scene"] == "WM_Visual") ? 2 : int.Parse(levelData["insVid"].Split(',')[level].Trim());
      if (insVidCount > vidIndex) skipBtn.SetActive(true);

      videoPlayer.clip = insVid[vidIndex];
      videoPlayer.Play();

      videoPlayer.loopPointReached += CheckEnd;
    }
    InvokeRepeating("UpdateTimer", 0f, 60f);
  }

  private void Update()
  {
    if (Time.timeScale == 0f && videoPlayer.isPlaying) videoPlayer.Pause();
    else if (Time.timeScale == 1f && !videoPlayer.isPlaying) videoPlayer.Play();
  }

  private void UpdateTimer() { FindFirstObjectByType<Panel>()?.UpdateInactivityTimer(); }
  private void CheckEnd(UnityEngine.Video.VideoPlayer vp)
  {
    EndVideo();
  }

  public void EndVideo()
  {
    CancelInvoke("UpdateTimer");
    UpdateTimer();
    videoPlayer.Stop();

    Dictionary<string, string> levelData = LevelManager.Instance.GetLevelData();
    if (levelData["levelID"] == null) return;
    int levelID = int.Parse(levelData["levelID"]);

    List<string> insVidList = new List<string>(guest["insVid"].Split(','));
    if (insVidList.Count <= levelID)
      while (insVidList.Count <= levelID)
        insVidList.Add("0");

    if (int.Parse(insVidList[levelID]) < vidIndex + 1)
    {
      insVidList[levelID] = (vidIndex + 1).ToString();
      guest["insVid"] = string.Join(",", insVidList);
    }

    LevelManager.Instance.StartGame();
    this.gameObject.SetActive(false);
  }
}
