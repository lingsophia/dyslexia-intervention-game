using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.UI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.IO;
using UnityEngine.Networking;

public class Record_RDN : LevelBehaviour
{
  public AudioSource audioSource;
  public CompleteModal modal;
  public TextMeshProUGUI qNumText;
  public Panel panel;
  private int qNum = 0;
  public GameObject btn_1, btn_2;
  private string[] QAList;
  public Text questionText;

  // Level Settings
  private int lvl = 1;
  private string questionPathR = "";

  // Backend Answer Data
  private float start_timer = 0f;
  private float totalTime = 0f;
  private float audioCompleteTime;

  // single cached game name
  private string gameName = "Record_RDN";
  public int attempt = 1;

  // Recording-related fields
  private AudioClip recording;
  private int recordingFrequency = 44100;
  private bool isRecording = false;
  private bool isPreparingRecording = false;
  private string microphoneDeviceName;
  public string fileName => $"{Utils.username};L{lvl}_T{attempt}_A{qNum + 1}.wav";
  public string filePath { get => Path.Combine(Application.persistentDataPath, "Recording", fileName); }
  private List<AudioClip> notCompletedRecordings = new List<AudioClip>();

  protected override void Start()
  {
    base.Start();
    audioSource = gameObject.AddComponent<AudioSource>();

    lvl = (LevelManager.Instance != null && LevelManager.Instance.level > 0) ? LevelManager.Instance.level + 1 : 1;

    // initialize gameName once
    gameName = LevelManager.Instance != null && !string.IsNullOrEmpty(LevelManager.Instance.gameName) ? LevelManager.Instance.gameName : "Record_RDN";
  }
  protected override void StartGame()
  {
    Debug.Log("Record_RDN StartGame");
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
      Debug.Log(questionPathR);
      yield break;
    }
    string jsonString = jsonTextFile.text;

    if (string.IsNullOrEmpty(jsonString))
    {
      Debug.Log(jsonString);
      yield break;
    }
    Debug.Log(jsonString);
    QAList = JsonConvert.DeserializeObject<string[]>(jsonString);

    questionText.text = string.Join("\n", QAList);

    start_timer = Time.time;
  }
  public void ManualUpdateQuestion()
  {
    StartCoroutine(updateQuestion());
  }

  void Update()
  {
    if (isRecording && questionText.gameObject.transform.localPosition.y > 410f)
    {
      btn_2.GetComponent<Button>().interactable = true;
    }
  }

  IEnumerator updateQuestion()
  {
    Utils.SetButtonsEnabled(new[] { btn_1, btn_2 }, false);
    if (QAList == null || QAList.Length == 0)
    {
      Debug.Log("No more questions or no questions loaded.");
      yield break;
    }
    else if (qNum >= 2)
    {
      Debug.Log("All questions completed.");

      SetBackendData(new JObject
            {
                { "completed", true },
                { "totalTime", totalTime }
            });
      SendBackendData();
      modal.ShowText(null, totalTime, true);
      // panel.ShowResult($"恭喜完成！\n總用時: {totalTime:F2}秒");
      yield break;
    }
    questionText.gameObject.SetActive(false);

    yield return new WaitForSeconds(1f);
    questionText.transform.localPosition = new Vector3(questionText.transform.localPosition.x, 457.155f, questionText.transform.localPosition.z);
    questionText.gameObject.SetActive(true);
    qNumText.text = $"第{qNum + 1}次嘗試";
    Debug.Log("Updating to question " + (qNum + 1).ToString());
    float startY = 457.155f;
    float targetY = -936.4f;
    float duration = 1f;
    float elapsed = 0f;
    while (elapsed < duration)
    {
      elapsed += Time.deltaTime;
      float t = elapsed / duration;
      float newY = Mathf.Lerp(startY, targetY, t);
      questionText.transform.localPosition = new Vector3(questionText.transform.localPosition.x, newY, questionText.transform.localPosition.z);
      yield return null;
    }

    btn_1.GetComponent<Button>().interactable = true;
    btn_2.GetComponent<Button>().interactable = false;
    start_timer = Time.time;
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
    btn_1.GetComponent<Button>().interactable = false;
    isPreparingRecording = true;

    bool permissionGranted = false;
    yield return StartCoroutine(Utils.EnsureMicrophonePermission(granted => permissionGranted = granted));

    if (!permissionGranted)
    {
      isPreparingRecording = false;
      Debug.LogWarning("Microphone permission was denied.");
      btn_1.GetComponent<Button>().interactable = true;
      yield break;
    }

    microphoneDeviceName = Utils.GetDefaultMicrophoneDeviceName();
    if (string.IsNullOrEmpty(microphoneDeviceName))
    {
      isPreparingRecording = false;
      Debug.LogWarning("No microphone device found.");
      btn_1.GetComponent<Button>().interactable = true;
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
      yield break;
    }

    recording = startedClip;
    isRecording = true;
    start_timer = Time.time;
    Debug.Log("start record");
  }

  public void finishR()
  {
    Utils.SetButtonsEnabled(new[] { btn_1, btn_2 }, false);

    if (!isRecording || recording == null)
    {
      Debug.LogWarning("No active recording to finish.");
      if (qNum >= 2)
      {
        StartCoroutine(updateQuestion());
      }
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

    // Confirm to Submit?
    panel.SetText("確認提交?");
    panel.SetGreenBtn("確認", () =>
    {
      string currentFileName = fileName;
      string currentFilePath = filePath;
      SaveMedia(notCompletedRecordings, currentFileName, currentFilePath);

      float time = Time.time - start_timer;
      totalTime += time;

      SendSaveMediaRequest(currentFileName, currentFilePath, LevelManager.Instance.gameName);

      AddBackendResult(new JObject
      {
        { "attempt", qNum + 1 },
        { "time", time },
        { "question", string.Join("|", QAList) },
      });

      qNum++;
      StartCoroutine(updateQuestion());
    });
    panel.SetRedBtn("繼續錄音", () => { startR(); });
    panel.DisableBG();
    panel.OpenPanel();
  }
}
