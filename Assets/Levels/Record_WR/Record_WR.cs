using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.UI;
using Newtonsoft.Json;
using System.IO;
using UnityEngine.Networking;
using Newtonsoft.Json.Linq;

public class Record_WR : LevelBehaviour
{
  public AudioSource audioSource;
  public TextMeshProUGUI qNumText;
  public GameObject feedback;
  public CompleteModal modal;
  public Panel panel;
  private int qNum = 0;
  private int AnsIdx;
  public GameObject btn_1, btn_2, leftBtn, rightBtn;
  private string[] QAList;
  public Text prevQuestionText, questionText, nextQuestionText;

  // Level Settings
  private int lvl = 1;
  private string questionPathR = "";

  // Backend Answer Data
  private float start_timer = 0f;
  private float totalTime = 0f;
  private float audioCompleteTime;
  private List<float> questionTimes;
  private float qStartTime;

  // single cached game name
  private string gameName = "Record_WR";
  public int attempt = 1;

  // Recording-related fields
  private AudioClip recording;
  private int recordingFrequency = 44100;
  private bool isRecording = false;
  private bool isPreparingRecording = false;
  private string microphoneDeviceName;
  public string fileName => $"{Utils.username};L{lvl}_T{attempt}.wav";
  public string filePath { get => Path.Combine(Application.persistentDataPath, "Recording", fileName); }
  private List<AudioClip> notCompletedRecordings = new List<AudioClip>();

  // Carousel positions
  private const float LEFT_X = -1200f;
  private const float CENTER_X = 0f;
  private const float RIGHT_X = 1200f;
  private const float SCROLL_DURATION = 0.3f;

  protected override void Start()
  {
    base.Start();
    audioSource = gameObject.AddComponent<AudioSource>();

    lvl = (LevelManager.Instance != null && LevelManager.Instance.level > 0) ? LevelManager.Instance.level + 1 : 1;

    // initialize gameName once
    gameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName) ? LevelManager.Instance.gameName : "Record_WR";
  }
  protected override void StartGame()
  {
    Debug.Log("Record_WR StartGame");
    SetBackendData(new JObject
    {
    { "completed", false },
    });
    StartCoroutine(InitAndStart());
  }

  private IEnumerator InitAndStart()
  {
    questionPathR = string.Format("{0}/R{1}", gameName, lvl);

    var jsonTextFile = Resources.Load<TextAsset>(questionPathR);
    if (jsonTextFile == null)
    {
      yield break;
    }
    string jsonString = jsonTextFile.text;

    if (string.IsNullOrEmpty(jsonString))
    {
      yield break;
    }
    Debug.Log(jsonString);
    QAList = JsonConvert.DeserializeObject<string[]>(jsonString);

    questionTimes = new List<float>(new float[QAList.Length]);
    start_timer = Time.time;
    InitializeCarousel();
    SetBackendData(new JObject { { "maxScore", QAList != null ? QAList.Length : 0 } });
    yield return StartCoroutine(updateQuestion());
  }

  private void InitializeCarousel()
  {
    // Set initial positions
    prevQuestionText.transform.localPosition = new Vector3(LEFT_X, prevQuestionText.transform.localPosition.y, prevQuestionText.transform.localPosition.z);
    questionText.transform.localPosition = new Vector3(CENTER_X, questionText.transform.localPosition.y, questionText.transform.localPosition.z);
    nextQuestionText.transform.localPosition = new Vector3(RIGHT_X, nextQuestionText.transform.localPosition.y, nextQuestionText.transform.localPosition.z);

    // Set initial text content
    UpdateCarouselText();
  }

  private void UpdateCarouselText()
  {
    // Previous question text
    if (qNum > 0)
    {
      prevQuestionText.text = QAList[qNum - 1];
      prevQuestionText.gameObject.SetActive(true);
    }
    else
    {
      prevQuestionText.text = "";
      prevQuestionText.gameObject.SetActive(false);
    }

    // Current question text
    if (qNum >= 0 && qNum < QAList.Length)
    {
      questionText.text = QAList[qNum];
      questionText.gameObject.SetActive(true);
    }

    // Next question text
    if (qNum < QAList.Length - 1)
    {
      nextQuestionText.text = QAList[qNum + 1];
      nextQuestionText.gameObject.SetActive(true);
    }
    else
    {
      nextQuestionText.text = "";
      nextQuestionText.gameObject.SetActive(false);
    }
  }

  private void UpdateNavigationButtons()
  {
    // Disable left button if at first question
    if (leftBtn != null)
    {
      leftBtn.GetComponent<Button>().interactable = qNum > 0;
    }

    // Disable right button if at last question
    if (rightBtn != null)
    {
      rightBtn.GetComponent<Button>().interactable = qNum < QAList.Length - 1;
    }
  }

  public void OnLeftButtonClicked()
  {
    if (qNum <= 0) return;

    // Accumulate time for current question
    questionTimes[qNum] += Time.time - qStartTime;

    StartCoroutine(ScrollCarouselLeft());
  }

  public void OnRightButtonClicked()
  {
    if (qNum >= QAList.Length - 1) return;

    // Accumulate time for current question
    questionTimes[qNum] += Time.time - qStartTime;

    StartCoroutine(ScrollCarouselRight());
  }

  private IEnumerator ScrollCarouselLeft()
  {
    // Disable buttons during animation
    SetNavigationButtonsInteractable(false);

    // Animate: prev -> center, center -> right
    StartCoroutine(ScrollText(prevQuestionText.transform, LEFT_X, CENTER_X, SCROLL_DURATION));
    StartCoroutine(ScrollText(questionText.transform, CENTER_X, RIGHT_X, SCROLL_DURATION));
    yield return new WaitForSeconds(SCROLL_DURATION);

    // Update question index
    qNum--;

    // Swap references and reset positions
    var temp = nextQuestionText;
    nextQuestionText = questionText;
    questionText = prevQuestionText;
    prevQuestionText = temp;

    // Reset the new prev text position to left (it was the old next)
    prevQuestionText.transform.localPosition = new Vector3(LEFT_X, prevQuestionText.transform.localPosition.y, prevQuestionText.transform.localPosition.z);

    // Update text content and buttons
    UpdateCarouselText();
    UpdateNavigationButtons();
    qNumText.text = $"No. {qNum + 1}/{QAList.Length}";

    // Reset start time for new question
    qStartTime = Time.time;
  }

  private IEnumerator ScrollCarouselRight()
  {
    // Disable buttons during animation
    SetNavigationButtonsInteractable(false);

    // Animate: center -> left, next -> center
    StartCoroutine(ScrollText(questionText.transform, CENTER_X, LEFT_X, SCROLL_DURATION));
    StartCoroutine(ScrollText(nextQuestionText.transform, RIGHT_X, CENTER_X, SCROLL_DURATION));
    yield return new WaitForSeconds(SCROLL_DURATION);

    // Update question index
    qNum++;

    // Swap references and reset positions
    var temp = prevQuestionText;
    prevQuestionText = questionText;
    questionText = nextQuestionText;
    nextQuestionText = temp;

    // Reset the new next text position to right (it was the old prev)
    nextQuestionText.transform.localPosition = new Vector3(RIGHT_X, nextQuestionText.transform.localPosition.y, nextQuestionText.transform.localPosition.z);

    // Update text content and buttons
    UpdateCarouselText();
    UpdateNavigationButtons();
    qNumText.text = $"No. {qNum + 1}/{QAList.Length}";

    if (qNum >= QAList.Length - 1)
    {
      btn_2.GetComponent<Button>().interactable = true;
    }

    // Reset start time for new question
    qStartTime = Time.time;
  }

  private void SetNavigationButtonsInteractable(bool interactable)
  {
    if (leftBtn != null)
      leftBtn.GetComponent<Button>().interactable = interactable;
    if (rightBtn != null)
      rightBtn.GetComponent<Button>().interactable = interactable;
  }

  private IEnumerator ScrollText(Transform textTransform, float startX, float targetX, float duration)
  {
    float elapsed = 0f;
    while (elapsed < duration)
    {
      elapsed += Time.deltaTime;
      float t = elapsed / duration;
      float newX = Mathf.Lerp(startX, targetX, t);
      textTransform.localPosition = new Vector3(newX, textTransform.localPosition.y, textTransform.localPosition.z);
      yield return null;
    }
    // Ensure final position is exact
    textTransform.localPosition = new Vector3(targetX, textTransform.localPosition.y, textTransform.localPosition.z);
  }

  IEnumerator updateQuestion()
  {
    Utils.SetButtonsEnabled(new[] { btn_1, btn_2 }, false);
    if (QAList == null || QAList.Length == 0)
    {
      Debug.Log("No more questions or no questions loaded.");
      yield break;
    }
    else if (qNum >= QAList.Length)
    {
      Debug.Log("All questions completed.");

      for (int i = 0; i < QAList.Length; i++)
      {
        AddBackendResult(new JObject
        {
        { "time", questionTimes[i] },
        { "question", string.Join("|", QAList[i]) },
        });
      }

      totalTime = questionTimes.Sum();
      SetBackendData(new JObject
      {
        { "completed", true },
        { "maxScore", QAList != null ? QAList.Length : 0 },
        { "totalTime", totalTime }
      });
      SendBackendData();
      modal.ShowText(null, totalTime, true);
      yield break;
    }
    questionText.gameObject.SetActive(true);
    qNumText.text = $"No. {qNum + 1}/{QAList.Length}";
    UpdateCarouselText();
    SetNavigationButtonsInteractable(false);

    btn_1.GetComponent<Button>().interactable = true;
    btn_2.GetComponent<Button>().interactable = false;
    qStartTime = Time.time;
  }


  public void startR()
  {
    if (isRecording || isPreparingRecording)
    {
      Debug.LogWarning("Already recording.");
      return;
    }

    StartCoroutine(StartRecordingRoutine());
  }

  private IEnumerator StartRecordingRoutine()
  {
    UpdateNavigationButtons();
    btn_1.GetComponent<Button>().interactable = false;
    isPreparingRecording = true;

    bool permissionGranted = false;
    yield return StartCoroutine(Utils.EnsureMicrophonePermission(granted => permissionGranted = granted));

    if (!permissionGranted)
    {
      isPreparingRecording = false;
      Debug.LogWarning("Microphone permission was denied.");
      btn_1.GetComponent<Button>().interactable = true;
      UpdateNavigationButtons();
      yield break;
    }

    microphoneDeviceName = Utils.GetDefaultMicrophoneDeviceName();
    if (string.IsNullOrEmpty(microphoneDeviceName))
    {
      isPreparingRecording = false;
      Debug.LogWarning("No microphone device found.");
      btn_1.GetComponent<Button>().interactable = true;
      UpdateNavigationButtons();
      yield break;
    }

    recordingFrequency = Utils.ResolveMicrophoneFrequency(44100, microphoneDeviceName);

    bool headphonesPlugged = Utils.CheckHeadphonePlugged();
    if (!headphonesPlugged)
    {
      Debug.LogWarning("Headphones are not plugged in. Recording may not work properly.");
    }

    AudioClip startedClip = null;
    yield return StartCoroutine(Utils.StartMicrophoneWhenReady(
      microphoneDeviceName,
      300,
      recordingFrequency,
      clip => startedClip = clip,
      () => Debug.LogWarning("Microphone did not start after permission was granted.")));

    isPreparingRecording = false;
    if (startedClip == null)
    {
      btn_1.GetComponent<Button>().interactable = true;
      UpdateNavigationButtons();
      yield break;
    }

    recording = startedClip;
    isRecording = true;
    start_timer = Time.time;
    Debug.Log("start record");
  }

  public void finishR()
  {
    SetNavigationButtonsInteractable(false);

    if (!isRecording || recording == null)
    {
      Debug.LogWarning("No active recording to finish.");
      return;
    }

    // Get position before ending the microphone
    int position = Microphone.GetPosition(microphoneDeviceName);
    Microphone.End(microphoneDeviceName);
    isRecording = false;

    if (position <= 0)
    {
      Debug.LogWarning("No audio recorded.");
      return;
    }

    // position is the sample count (not multiplied by channels)
    int sampleCount = position;
    float[] data = new float[sampleCount * recording.channels];
    recording.GetData(data, 0);

    AudioClip recordingNew = AudioClip.Create("Recording", sampleCount, recording.channels, recording.frequency, false);
    recordingNew.SetData(data, 0);
    recording = recordingNew;

    notCompletedRecordings.Add(recording);

    float time = Time.time - start_timer;
    totalTime += time;

    // Accumulate time for current question before moving to next
    questionTimes[qNum] += Time.time - qStartTime;

    // Confirm to Submit?
    panel.SetText("確認提交?");
    panel.SetGreenBtn("確認", () =>
    {
      string currentFileName = fileName;
      string currentFilePath = filePath;
      SaveMedia(notCompletedRecordings, currentFileName, currentFilePath);
      SendSaveMediaRequest(currentFileName, currentFilePath, LevelManager.Instance.gameName);
      qNum++;
      // Reset start time for next question
      qStartTime = Time.time;
      StartCoroutine(updateQuestion());
    });
    panel.SetRedBtn("繼續錄音", () => { startR(); });
    panel.DisableBG();
    panel.OpenPanel();
  }

}
