using System;
using System.Collections.Generic;
using UnityEngine;

public enum BackendEnv { Local, Preview, Production, Unknown }

public static class Api
{
  public static string BackendUrl { get; private set; }
  public static string AuthUrl { get; private set; }
  public static BackendEnv Env { get; private set; }
  public static string EnvLabel { get; private set; }
  public static readonly string BasePath;
  public static readonly string PasswordLogin;
  public static readonly string AuthLogout;
  public static readonly string CheckTokenValid;
  public static readonly string TokenRefresh;
  public static readonly string SaveMedia;
  public static readonly string UserData;
  public static readonly string UserResult;
  public static readonly string GetAttemptCount;
  public static readonly string Health;
  public static readonly string AdaptiveModelCurrent;
  public static readonly string AdaptiveState;

  static Api()
  {
    TextAsset xmlText = Resources.Load<TextAsset>("env");

    if (xmlText != null)
    {
      string[] lines = xmlText.text.Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
      foreach (string line in lines)
      {
        if (line.StartsWith("BACKEND_URL="))
        {
          BackendUrl = line.Substring("BACKEND_URL=".Length).Trim();
        }
        if (line.StartsWith("AUTH_URL="))
        {
          AuthUrl = line.Substring("AUTH_URL=".Length).Trim();
        }
      }
    }

    if (string.IsNullOrEmpty(BackendUrl))
    {
      BackendUrl = "https://your-backend-api.com"; // Fallback
    }

    BasePath = BackendUrl + "/api/v1";
    ClassifyBackendEnv(BasePath);
    PasswordLogin = BasePath + "/auth/password-login/";
    AuthLogout = BasePath + "/auth/logout/";
    CheckTokenValid = BasePath + "/checkTokenValid/";
    TokenRefresh = BasePath + "/auth/refresh/";
    UserData = BasePath + "/userData";
    UserResult = BasePath + "/userResult";
    SaveMedia = BasePath + "/saveMedia";
    GetAttemptCount = BasePath + "/getAttemptCount";
    Health = BasePath + "/health";
    AdaptiveModelCurrent = BasePath + "/adaptive/models/current";
    AdaptiveState = BasePath + "/adaptive/state";
  }

  private static void ClassifyBackendEnv(string basePath)
  {
    Env = Classify(basePath);
    EnvLabel = LabelFor(Env, basePath);
  }

  public static BackendEnv Classify(string url)
  {
    ParseHost(url, out string hostLower, out _);

    if (hostLower.Contains("localhost") || hostLower.Contains("127.0.0.1") || hostLower == "::1")
      return BackendEnv.Local;
    if (hostLower.Contains("preview"))
      return BackendEnv.Preview;
    if (hostLower.Contains("idid.hku.hk") || hostLower.Contains("hku.hk"))
      return BackendEnv.Production;
    return BackendEnv.Unknown;
  }

  public static string LabelFor(BackendEnv env, string url)
  {
    switch (env)
    {
      case BackendEnv.Local: return "LOCAL";
      case BackendEnv.Preview: return "PREVIEW";
      case BackendEnv.Production: return "PROD";
      default:
        ParseHost(url, out _, out string fallback);
        return fallback;
    }
  }

  private static void ParseHost(string url, out string hostLower, out string fallbackLabel)
  {
    if (Uri.TryCreate(url, UriKind.Absolute, out Uri uri) && !string.IsNullOrEmpty(uri.Host))
    {
      hostLower = uri.Host.ToLowerInvariant();
      fallbackLabel = uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";
      return;
    }

    hostLower = (url ?? "").ToLowerInvariant();
    fallbackLabel = url;
  }
}
