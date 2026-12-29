using System;
using Newtonsoft.Json;

[Serializable]
public class UserResultData
{
    public string startTime;      // ISO 8601 format, e.g., "2024-01-15T10:30:00Z"
    public string endTime;        // ISO 8601 format
    public int? levelNum;         // Optional level number
    public int? totalScore;       // Optional total score
    public int? maxScore;         // Optional max score
    public float? totalTime;      // Optional total time in seconds
    public bool? completed;       // Optional completion status
    public string type;           // Game type/name
    public string result;         // JSON string of detailed results

    public UserResultData() { }

    public UserResultData(string gameType, int level)
    {
        type = gameType;
        levelNum = level;
    }

    public void SetStartTime(DateTime time)
    {
        startTime = time.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ");
    }

    public void SetEndTime(DateTime time)
    {
        endTime = time.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ");
    }

    public string ToJson()
    {
        return JsonConvert.SerializeObject(this, new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore
        });
    }

    /// <summary>
    /// Creates a UserResultData with common fields populated
    /// </summary>
    public static UserResultData Create(
        string gameType,
        int level,
        DateTime startTime,
        DateTime endTime,
        float totalTime,
        int totalScore = 0,
        int maxScore = 0,
        bool completed = true,
        string resultJson = null)
    {
        var data = new UserResultData
        {
            type = gameType,
            levelNum = level,
            totalTime = totalTime,
            totalScore = totalScore,
            maxScore = maxScore,
            completed = completed,
            result = resultJson
        };
        data.SetStartTime(startTime);
        data.SetEndTime(endTime);
        return data;
    }
}
