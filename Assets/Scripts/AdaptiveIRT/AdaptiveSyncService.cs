using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace AdaptiveIRT
{
    public sealed class AdaptiveSyncService : MonoBehaviour
    {
        [Serializable]
        private sealed class ModelManifest
        {
            public int schemaVersion;
            public string modelVersion;
            public string sha256;
            public string downloadUrl;
        }

        [Serializable]
        private sealed class ServerState
        {
            public string abilityGroup;
            public string modelVersion;
            public float theta;
        }

        [Serializable]
        private sealed class SyncResponse
        {
            public List<ServerState> states;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<AdaptiveSyncService>() != null)
            {
                return;
            }
            GameObject host = new GameObject("AdaptiveIRT.Sync");
            DontDestroyOnLoad(host);
            host.AddComponent<AdaptiveSyncService>();
        }

        private IEnumerator Start()
        {
            AdaptiveModelRepository.LoadBestAvailable();
            while (true)
            {
                if (!string.IsNullOrEmpty(Utils.token))
                {
                    yield return SyncModel();
                    yield return SyncState();
                }
                yield return new WaitForSecondsRealtime(60f);
            }
        }

        private IEnumerator SyncModel()
        {
            using (UnityWebRequest request = UnityWebRequest.Get(Api.AdaptiveModelCurrent))
            {
                Utils.ApplyAuthHeader(request);
                request.timeout = 10;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    yield break;
                }
                ModelManifest manifest = JsonConvert.DeserializeObject<ModelManifest>(request.downloadHandler.text);
                IrtModel current = AdaptiveModelRepository.LoadBestAvailable();
                if (manifest == null || string.IsNullOrEmpty(manifest.downloadUrl)
                    || (current != null && current.ModelVersion == manifest.modelVersion))
                {
                    yield break;
                }
                using (UnityWebRequest download = UnityWebRequest.Get(manifest.downloadUrl))
                {
                    Utils.ApplyAuthHeader(download);
                    download.timeout = 20;
                    yield return download.SendWebRequest();
                    if (download.result != UnityWebRequest.Result.Success)
                    {
                        yield break;
                    }
                    string error;
                    if (!AdaptiveModelRepository.Install(download.downloadHandler.text, manifest.sha256, out error))
                    {
                        Debug.LogWarning("[AdaptiveIRT] Model update rejected: " + error);
                    }
                }
            }
        }

        private IEnumerator SyncState()
        {
            using (UnityWebRequest request = UnityWebRequest.Get(Api.AdaptiveState))
            {
                Utils.ApplyAuthHeader(request);
                request.timeout = 10;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    yield break;
                }
                SyncResponse response = JsonConvert.DeserializeObject<SyncResponse>(request.downloadHandler.text);
                if (response == null || response.states == null)
                {
                    yield break;
                }
                foreach (ServerState state in response.states)
                {
                    AdaptiveStateStore.ApplyServerTheta(state.modelVersion, state.abilityGroup, state.theta);
                }
            }
        }
    }
}
