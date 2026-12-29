using UnityEngine;
using Random = UnityEngine.Random;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Collections;
using System;
using System.Linq;
using TMPro;
using UnityEngine.UI;
using Newtonsoft.Json.Linq;
using AdaptiveIRT;

public class Rhythm_Dis : LevelBehaviour
{
  private const int DifficultyCount = 4;
  private const int ChallengeQuestionCount = 23;
  private const float TargetSuccessProbability = 0.7f;

  public Avatar avatar;
  public AudioSource audioSource;
  public TextMeshProUGUI qNumText;
  public List<Transform> drums;
  public GameObject sameBtn, diffBtn;
  public Feedback feedback;
  public CompleteModal modal;

  private List<Question> questions = new List<Question>();
  private HashSet<string> askedQuestions = new HashSet<string>();
  private AdaptiveIrtRuntimeBridge adaptiveIrt;
  private int qNum = 1, correctCount = 0;
  private float qStartTime, totalTime = 0f;
  private bool isFreeMode = false;

  private sealed class Question
  {
    public string[] row;
    public int level;
  }

  protected override void Start()
  {
    base.Start();

    adaptiveIrt = AdaptiveIrtRuntimeBridge.Create(GameName, GameName, this);
  }

  protected override void StartGame()
  {
    isFreeMode = LevelManager.Instance.isFreeMode;
    BuildSessionQuestions();
    SelectCurrentQuestion();

    SetBackendData(new JObject
    {
      { "completed", false },
      { "maxScore", isFreeMode ? questions.Count : ChallengeQuestionCount },
      { "mode", isFreeMode ? "free" : "challenge" }
    });
    avatar.Set("suits", "rhythm_boy");
    StartCoroutine(PlayAudio());
  }

  private void BuildSessionQuestions()
  {
    questions.Clear();
    askedQuestions.Clear();
    string[][] rows = JsonConvert.DeserializeObject<string[][]>(LoadJson("Rhythm_Dis/Data"));
    if (rows == null
      || rows.Length == 0
      || rows.Length % DifficultyCount != 0
      || rows.Any(row => row == null || row.Length < 4))
      throw new System.InvalidOperationException("Rhythm_Dis/Data.json must contain four equally sized difficulty banks.");

    // Data.json preserves the former L1-L4 ordering, so contiguous row blocks retain their IRT levels.
    int questionsPerDifficulty = rows.Length / DifficultyCount;
    for (int index = 0; index < rows.Length; index++)
    {
      questions.Add(new Question
      {
        row = rows[index],
        level = index / questionsPerDifficulty + 1
      });
    }

    Shuffle(questions);
  }

  private void Shuffle<T>(IList<T> items)
  {
    for (int i = items.Count - 1; i > 0; i--)
    {
      int randomIndex = Random.Range(0, i + 1);
      (items[i], items[randomIndex]) = (items[randomIndex], items[i]);
    }
  }

  private IEnumerator PlayAudio()
  {
    Question currentQuestion = questions[CurrentQuestionIndex];

    qNumText.text = isFreeMode
      ? $"第 {qNum} 題"
      : $"第 {qNum} / {ChallengeQuestionCount} 題";
    yield return new WaitForSeconds(1f);

    for (int i = 0; i < 2; i++)
    {
      var anim = drums[i].GetChild(0).GetComponent<Animation>();
      anim.Play();
      drums[i].GetComponent<Image>().color = new Color(1f, 1f, 1f, 1f);
      float totalDuration = 0f;
      foreach (char c in currentQuestion.row[i + 1] + "0")
      {
        int duration = int.Parse(c.ToString());
        float waitTime = 0.25f * duration;
        totalDuration += waitTime;

        audioSource.Play();
        yield return new WaitForSeconds(0.15f); // Audio length
        audioSource.Stop(); // force cut to prevent overlap / loop
        yield return new WaitForSeconds(waitTime - 0.15f);
      }
      // Wait for animation to finish if longer than audio
      float animLength = anim.clip.length;
      if (animLength > totalDuration)
      {
        yield return new WaitForSeconds(animLength - totalDuration);
      }
      drums[i].GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
      anim.Stop();
      yield return new WaitForSeconds(0.5f);
    }

    qStartTime = Time.time;
    sameBtn.SetActive(true);
    diffBtn.SetActive(true);
  }

  public void OnClick(bool isSame)
  {
    sameBtn.SetActive(false);
    diffBtn.SetActive(false);

    Question currentQuestion = questions[CurrentQuestionIndex];
    bool correctAns = String.Compare(currentQuestion.row[3], "Same") == 0;

    AddBackendResult(new JObject
    {
      { "userChoice", isSame ? "Same" : "Diff" },
      { "correctChoice", currentQuestion.row[3] },
      { "score", isSame == correctAns ? 1 : 0 },
      { "time", Time.time - qStartTime },
      { "diff", currentQuestion.row[0]},
      { "clip1", currentQuestion.row[2]},
      { "clip2", currentQuestion.row[1]}
    });

    string itemId = BuildAdaptiveItemId(currentQuestion.row);
    askedQuestions.Add(itemId);
    if (isSame == correctAns)
    {
      correctCount++;
      feedback.Show(true);
    }
    else
      feedback.Show(false);

    totalTime += Time.time - qStartTime;
    if (adaptiveIrt != null)
      adaptiveIrt.RecordResponse(itemId, isSame == correctAns ? 1 : -1, Time.time - qStartTime, GameName);
    qNum += 1;
    if (!isFreeMode && qNum > ChallengeQuestionCount)
    {
      modal.ShowText((float)correctCount / ChallengeQuestionCount);
      SetBackendData(new JObject
      {
        { "completed", true },
        { "totalScore", correctCount },
        { "totalTime", totalTime }
      });
      SendBackendData(!isFreeMode);
      return;
    }
    if (isFreeMode && askedQuestions.Count == questions.Count)
    {
      // Begin another free-play pass only after all bank items have been presented.
      askedQuestions.Clear();
      Shuffle(questions);
    }
    SelectCurrentQuestion();
    StartCoroutine(PlayAudio());
  }

  private void SelectCurrentQuestion()
  {
    int currentQuestionIndex = CurrentQuestionIndex;
    Question fallbackQuestion = questions.FirstOrDefault(
      question => !askedQuestions.Contains(BuildAdaptiveItemId(question.row)));
    if (fallbackQuestion == null)
      throw new System.InvalidOperationException("Rhythm_Dis has no unanswered question to select.");

    if (adaptiveIrt == null)
    {
      MoveQuestionToCurrent(fallbackQuestion, currentQuestionIndex);
      return;
    }

    // The bridge selects one level at a time; compare each level's best predicted success to the target.
    float bestDistance = float.MaxValue;
    int selectedLevel = fallbackQuestion.level;
    string selectedItemId = BuildAdaptiveItemId(fallbackQuestion.row);
    for (int level = 1; level <= DifficultyCount; level++)
    {
      string[][] levelRows = GetUnaskedRows(level);
      if (levelRows.Length == 0) continue;

      AdaptiveItemDecision decision = adaptiveIrt.ApplyToRows(
        GameName,
        level,
        0,
        levelRows.Length,
        levelRows,
        BuildAdaptiveItemId,
        GameName);
      if (decision == null || string.IsNullOrEmpty(decision.itemId)) continue;

      float distance = Mathf.Abs(decision.predictedSuccess - TargetSuccessProbability);
      if (distance < bestDistance)
      {
        bestDistance = distance;
        selectedLevel = level;
        selectedItemId = decision.itemId;
      }
    }

    // Set the bridge's active level and decision for recording the answer to the selected item.
    string[][] selectedRows = GetUnaskedRows(selectedLevel);
    AdaptiveItemDecision selectedDecision = adaptiveIrt.ApplyToRows(
      GameName,
      selectedLevel,
      0,
      selectedRows.Length,
      selectedRows,
      BuildAdaptiveItemId,
      GameName);
    if (selectedDecision != null && !string.IsNullOrEmpty(selectedDecision.itemId))
      selectedItemId = selectedDecision.itemId;

    Question selectedQuestion = questions.FirstOrDefault(
      question => BuildAdaptiveItemId(question.row) == selectedItemId);
    if (selectedQuestion == null)
      selectedQuestion = fallbackQuestion;
    MoveQuestionToCurrent(selectedQuestion, currentQuestionIndex);
  }

  private string[][] GetUnaskedRows(int level)
  {
    return questions
      .Where(question => question.level == level && !askedQuestions.Contains(BuildAdaptiveItemId(question.row)))
      .Select(question => question.row)
      .ToArray();
  }

  private void MoveQuestionToCurrent(Question question, int currentQuestionIndex)
  {
    int selectedQuestionIndex = questions.IndexOf(question);
    if (selectedQuestionIndex >= 0 && selectedQuestionIndex != currentQuestionIndex)
      (questions[currentQuestionIndex], questions[selectedQuestionIndex]) = (questions[selectedQuestionIndex], questions[currentQuestionIndex]);
  }

  private int CurrentQuestionIndex => isFreeMode ? (qNum - 1) % questions.Count : qNum - 1;

  private string BuildAdaptiveItemId(string[] row)
  {
    if (row == null || row.Length < 3) return "";
    return $"{GameName}::{row[0]}::{row[1]}::{row[2]}";
  }
}
