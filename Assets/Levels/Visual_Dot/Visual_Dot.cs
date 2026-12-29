using UnityEngine;
using Random = UnityEngine.Random;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Newtonsoft.Json.Linq;

public class Visual_Dot : LevelBehaviour
{
  public GameObject dotPrefab, dotContainer;
  public TextMeshProUGUI notifyText, qNumText;
  public Feedback feedback;
  public CompleteModal modal;

  // Rotation values exactly as the Arrow_* buttons pass them to Answer():
  // Arrow_T sends 0, Arrow_L sends 90, Arrow_B sends 180, Arrow_R sends 270.
  private const int Up = 0, Left = 90, Down = 180, Right = 270;
  private static readonly int[] HorizontalOnly = { Left, Right };
  private static readonly int[] AllDirections = { Up, Left, Down, Right };

  // Free mode is a set sequence: identical for every player and every session, so
  // practice runs are directly comparable and nothing depends on the RNG seed.
  // First 10 trials are horizontal-only, last 10 introduce up/down.
  private static readonly int[] FreeSequence =
  {
    Left, Right, Right, Left, Left, Right, Right, Left, Left, Right,
    Up, Down, Left, Right, Up, Down, Left, Right, Up, Down,
  };

  private const int ChallengeLength = 20;
  // Free mode lets a missed item come back; Challenge gives one shot per item.
  private const int FreeMaxAttempts = 3, ChallengeMaxAttempts = 1;
  // The old limit was "6 - level % 5", which is a constant now that levels are gone.
  // Difficulty is carried by the coherence staircase instead.
  private const float ResponseTimeLimitSeconds = 6f;

  // One presented stimulus. In Free mode a missed trial keeps its identity and is
  // pushed back into the queue, so attemptsUsed follows the item, not the slot.
  private sealed class Trial
  {
    public int direction;
    public bool fourDirections;
    public int attemptsUsed;
  }

  private bool test = false; // If the dots are in test mode (having a direction pattern)
  private float rotation = 0f;
  private int dotCount = 0;

  // Data to backend
  private JObject data = new JObject();
  private float qStartTime, renderStartTime, dotPercentage;

  // Stats for showing results
  private int correctCount = 0;
  private float totalTime = 0f;

  private bool isFreeMode = false;
  private int maxAttempts = ChallengeMaxAttempts;
  private int distinctItemCount, itemsRetired = 0;
  // Remaining trials, front first. Free-mode retries are re-inserted further back.
  private List<Trial> queue;
  // Up/down are never correct in the first half, so their buttons stay hidden until
  // the four-direction phase starts. Once it has started they stay visible for the
  // rest of the session -- re-hiding them for a requeued horizontal item would tell
  // the player the answer is left or right.
  private bool fourDirectionPhase = false;
  private GameObject arrowUp, arrowDown;

  // Called by LevelBehaviour when insVid are done
  protected override void StartGame()
  {
    isFreeMode = LevelManager.Instance.isFreeMode;
    maxAttempts = isFreeMode ? FreeMaxAttempts : ChallengeMaxAttempts;
    queue = isFreeMode ? BuildFreeQueue() : BuildChallengeQueue(ChallengeLength);
    distinctItemCount = queue.Count;

    // Cached before the first SetActive(false): GameObject.Find only sees active objects.
    arrowUp = GameObject.Find("Arrow_T");
    arrowDown = GameObject.Find("Arrow_B");

    // Save initial level data
    SetBackendData(new JObject {
      { "completed", false },
      { "maxScore", distinctItemCount },
      { "mode", isFreeMode ? "free" : "challenge" },
    });

    // Start spawning dots
    InvokeRepeating("RenderDot", 0, 0.01f);
    dotPercentage = 1;

    // Schedule first test
    NextQuestion();
  }

  private List<Trial> BuildFreeQueue()
  {
    int half = Mathf.CeilToInt(FreeSequence.Length / 2f);
    return FreeSequence
      .Select((direction, index) => new Trial { direction = direction, fourDirections = index >= half })
      .ToList();
  }

  // Challenge is randomised but counterbalanced: each half holds as close to equal
  // counts per direction as its length allows, then is shuffled. Independent
  // per-trial draws would let a 10-trial half come out 9 left / 1 right.
  private List<Trial> BuildChallengeQueue(int length)
  {
    int half = Mathf.CeilToInt(length / 2f);
    List<Trial> trials = new List<Trial>(length);
    foreach (int direction in BalancedBlock(HorizontalOnly, half))
      trials.Add(new Trial { direction = direction, fourDirections = false });
    foreach (int direction in BalancedBlock(AllDirections, length - half))
      trials.Add(new Trial { direction = direction, fourDirections = true });
    return trials;
  }

  private List<int> BalancedBlock(int[] pool, int count)
  {
    List<int> block = new List<int>(count);
    for (int i = 0; i < count / pool.Length; i++) block.AddRange(pool);
    // Spread any remainder over a random subset so no direction is systematically favoured.
    List<int> leftovers = Shuffle(pool.ToList());
    for (int i = 0; i < count % pool.Length; i++) block.Add(leftovers[i]);
    return Shuffle(block);
  }

  // Fisher-Yates on UnityEngine.Random, which LevelBehaviour.Start() seeds per player
  // and play count, so any single attempt stays reproducible.
  private List<int> Shuffle(List<int> items)
  {
    for (int i = items.Count - 1; i > 0; i--)
    {
      int j = Random.Range(0, i + 1);
      (items[i], items[j]) = (items[j], items[i]);
    }
    return items;
  }

  private void NextQuestion()
  {
    Trial current = queue[0];
    current.attemptsUsed += 1;

    qNumText.text = "第 " + (itemsRetired + 1).ToString() + " / " + distinctItemCount.ToString() + " 題";
    test = false;
    renderStartTime = 0;

    if (current.fourDirections) fourDirectionPhase = true;
    if (arrowUp != null) arrowUp.SetActive(fourDirectionPhase);
    if (arrowDown != null) arrowDown.SetActive(fourDirectionPhase);

    qStartTime = Time.time;

    Invoke("SetTestOn", Random.Range(3f, 4f));
  }

  private void SetTestOn()
  {
    test = true;
    notifyText.text = "規律出現!!!\nPattern NOW!!!";
    renderStartTime = Time.time - qStartTime;
    data["renderStart"] = renderStartTime;
    data["renderComplete"] = -1; // Default when user click early
    dotCount = 0;
    rotation = queue[0].direction;

    Invoke("SetTestFail", ResponseTimeLimitSeconds);
  }

  // Only invoked by script, aka fail if no ans in time
  private void SetTestFail()
  {
    data["score"] = 0;
    data["userChoice"] = -1;
    HandleAns(false);
  }

  // Called by UI buttons
  public void Answer(float direction)
  {
    if (!test)
    {
      notifyText.text = "規律未出現!";
      return;
    }
    CancelInvoke("SetTestFail");

    data["score"] = direction == rotation ? 1 : 0;
    data["userChoice"] = direction;

    HandleAns(direction == rotation);
  }

  private void HandleAns(bool isCorrect)
  {
    Trial current = queue[0];

    data["correctChoice"] = rotation;
    data["attempt"] = current.attemptsUsed;
    data["coherence"] = dotPercentage;
    float responseTime = Time.time - qStartTime - renderStartTime;
    data["time"] = responseTime;

    AddBackendResult(data, isCorrect || current.attemptsUsed >= maxAttempts);
    data = new JObject(); // Clear data for next question

    // Motion-coherence staircase: harder after a correct answer, easier after a wrong
    // one. This is the game's difficulty mechanism and is unrelated to the IRT model --
    // Visual_Dot is not one of that model's tasks.
    dotPercentage += isCorrect ? -0.1f : 0.1f;
    if (dotPercentage < 0.1f) dotPercentage = 0.1f;
    if (dotPercentage > 1f) dotPercentage = 1f;

    totalTime += responseTime;
    notifyText.text = "";
    feedback.Show(isCorrect);

    queue.RemoveAt(0);
    if (!isCorrect && current.attemptsUsed < maxAttempts)
    {
      // Give the item back later rather than replaying it immediately, so the player
      // is not simply repeating the pattern they have just missed. Only when nothing
      // else is left does it come straight back.
      int earliest = Mathf.Min(1, queue.Count);
      queue.Insert(Random.Range(earliest, queue.Count + 1), current);
    }
    else
    {
      itemsRetired += 1;
      if (isCorrect) correctCount += 1;
    }

    if (queue.Count == 0)
    {
      if (!isFreeMode)
      {
        CancelInvoke("RenderDot");
        modal.ShowText(correctCount / (float)distinctItemCount, totalTime);
        SetBackendData(new JObject {
          { "completed", true },
          { "totalTime", Time.time - levelStartTime },
          { "totalScore", correctCount },
        });
        SendBackendData();
      }
      else
      {
        queue = BuildFreeQueue();
      }
    }
    NextQuestion();
  }

  private void RenderDot()
  {
    // Spawn dot at random position within a 600x600 area
    Vector3 position = new Vector3(Random.Range(-600f, 600f), Random.Range(-600f, 600f), 0);
    GameObject dot = Instantiate(dotPrefab, position, Quaternion.identity, dotContainer.transform);
    dot.transform.SetParent(dotContainer.transform, false);
    // destroy after 1 sec (so it won't clog memory)
    UnityEngine.Object.Destroy(dot, 1.0f);

    // When test is true, a dotPercentage share of the dots move in the answer direction
    // and the rest scatter; the staircase lowers that share as the player succeeds.
    if (test && Random.value < dotPercentage)
    {
      dot.transform.Rotate(new Vector3(0, 0, rotation));
      dotCount += 1;
    }
    else
    {
      float direction = Random.Range(0f, 8f) * 45;
      dot.transform.Rotate(new Vector3(0, 0, direction));
    }

    // Record the time when the dots meet the question requirement
    if (renderStartTime != 0 && dotPercentage * 100 < dotCount)
    {
      data["renderComplete"] = Time.time - qStartTime;
      renderStartTime = 0; // Only record the first time the requirement is met
    }

    // Make dot move at the direction it is facing
    dot.GetComponent<Rigidbody2D>().linearVelocity = dot.transform.up * 150f;
  }
}
