// For touch simulation in editor
#if UNITY_EDITOR
using UnityEngine.InputSystem.EnhancedTouch;
#endif
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using System.Collections.Generic;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.InputSystem;
using Newtonsoft.Json.Linq;
public class Panel : MonoBehaviour
{

  public GameObject BG, Content, greenBtn, redBtn;
  public TextMeshProUGUI text;

  private UnityEngine.Events.UnityAction greenBtnAction, redBtnAction;
  private float lastInputTime;
  private bool inactivityShown = false;
  private string exitReason = "quit";

  private List<string> gameScenes = new List<string> {
    "Visual_Dot", "Visual_Click", "WM_Visual",
    "Pitch_Dis", "Rhythm_Dis", "Pitch_Match", "Rhythm_Rep", "WM_Auditory",
    "PA_Onset", "OR_Radical", "PA_Rhyme", "OR_Sub", "PA_Tone", "PA_Tone(HigherLevel)",
    "MA_Char", "OPC_1_Drop", "MA_SX",  "OPC_2_Pick", "SX_Order",
    "Record_RDN", "Record_WR"
  };

  void Start()
  {
    lastInputTime = Time.time;

    InputSystem.onAnyButtonPress.Call(currentAction =>
    {
      lastInputTime = Time.time;
      inactivityShown = false;
    });

    // Touch input listener for inactivity reset
#if UNITY_EDITOR
    TouchSimulation.Enable(); // Only enable in editor
#endif
    InputSystem.onEvent += (inputEvent, device) =>
    {
      if (device is Touchscreen)
      {
        var touchscreen = (Touchscreen)device;
        if (touchscreen.touches.Count > 0 && touchscreen.touches[0].isInProgress)
        {
          lastInputTime = Time.time;
          inactivityShown = false;
        }
      }
    };
  }

  void Update()
  {
    // If 90 seconds of inactivity and not already shown, and not on excluded scenes
    string currentScene = SceneManager.GetActiveScene().name;
    if (!inactivityShown && Time.time - lastInputTime > 90f && gameScenes.Contains(currentScene))
    {
      inactivityShown = true;
      exitReason = "afk";

      // Send AFK data to backend
      var levelBehaviour = FindFirstObjectByType<LevelBehaviour>();
      if (levelBehaviour != null)
      {
        levelBehaviour.SetBackendData(new JObject
        {
          { "completed", false },
          { "exitReason", exitReason },
          { "totalScore", 0 },
          { "maxScore", 0 },
          { "totalTime", Time.time - levelBehaviour.levelStartTime }
        });
      }

      ResetPanel();
      DisableBG();
      text.text = "看來你在掛機，\n請返回目錄。";
      text.alignment = TextAlignmentOptions.Center;
      OpenPanel();
    }
  }

  public void UpdateInactivityTimer()
  {
    lastInputTime = Time.time;
    inactivityShown = false;
  }

  public void ClearBtns()
  {
    greenBtn.SetActive(false);
    redBtn.SetActive(false);
  }
  public void SetText(string msg)
  {
    text.text = msg;
    text.alignment = TextAlignmentOptions.Center;
  }

  public void SetGreenBtn(string msg, UnityEngine.Events.UnityAction onClick = null)
  {
    greenBtn.GetComponentInChildren<TextMeshProUGUI>().text = msg;
    if (greenBtnAction != null)
    {
      greenBtn.GetComponent<UnityEngine.UI.Button>().onClick.RemoveListener(greenBtnAction);
      greenBtnAction = null;
    }
    if (onClick != null)
    {
      greenBtnAction = onClick;
      greenBtn.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(onClick);
    }
    greenBtn.SetActive(true);
  }

  public void SetRedBtn(string msg, UnityEngine.Events.UnityAction onClick = null)
  {
    redBtn.GetComponentInChildren<TextMeshProUGUI>().text = msg;

    // Always remove BackToMainMenu to avoid multiple listeners
    redBtn.GetComponent<UnityEngine.UI.Button>().onClick.RemoveListener(BackToMainMenu);

    if (redBtnAction != null)
    {
      redBtn.GetComponent<UnityEngine.UI.Button>().onClick.RemoveListener(redBtnAction);
      redBtnAction = null;
    }
    if (onClick != null)
    {
      redBtnAction = onClick;
      redBtn.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(onClick);
    }
    redBtn.SetActive(true);
  }

  public void HideGreenBtn() { greenBtn.SetActive(false); }
  public void HideRedBtn() { redBtn.SetActive(false); }
  public void DisableBG() { BG.GetComponent<Button>().interactable = false; }

  public void OpenPanel()
  {
    Content.SetActive(true);
    BG.SetActive(true);
    Time.timeScale = 0f;
  }

  public void ClosePanel()
  {
    Content.SetActive(false);
    BG.SetActive(false);
    Time.timeScale = 1f;
  }

  public void ResetPanel()
  {
    exitReason = "quit";
    greenBtn.GetComponentInChildren<TextMeshProUGUI>().text = "繼續";
    redBtn.GetComponentInChildren<TextMeshProUGUI>().text = "離開";
    if (greenBtnAction != null)
      greenBtn.GetComponent<UnityEngine.UI.Button>().onClick.RemoveListener(greenBtnAction);
    if (redBtnAction != null)
      redBtn.GetComponent<UnityEngine.UI.Button>().onClick.RemoveListener(redBtnAction);

    redBtn.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(BackToMainMenu);
    greenBtn.SetActive(true);
    redBtn.SetActive(true);
    text.text = "要離開嗎？";
    text.alignment = TextAlignmentOptions.Center;
    BG.GetComponent<Button>().interactable = true;
  }

  public void OpenSetting(bool noBgClick = false)
  {
    ResetPanel();
    if (noBgClick) DisableBG();
    OpenPanel();
  }

  public void ShowResult(string msg)
  {
    ResetPanel();
    text.text = msg;
    text.alignment = TextAlignmentOptions.TopLeft;
    greenBtn.SetActive(false);
    redBtn.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(BackToMainMenu);
    OpenPanel();
  }

  private void BackToMainMenu()
  {
    var levelBehaviour = FindFirstObjectByType<LevelBehaviour>();
    if (levelBehaviour != null)
    {
      levelBehaviour.ExitLevelToStage(exitReason);
      return;
    }
    Utils.ForceStopMicrophone();
    LevelManager.Instance.GoToScene("Stage");
  }

  // Only for debug, should be removed in production
  public void SkipLevel()
  {
    var levelBehaviour = FindFirstObjectByType<LevelBehaviour>();
    if (levelBehaviour == null) return;

    levelBehaviour.SetBackendData(new JObject { { "skip", true } });
    levelBehaviour.SendBackendData();
    LevelManager.Instance.GoToScene("Stage");
  }
}
