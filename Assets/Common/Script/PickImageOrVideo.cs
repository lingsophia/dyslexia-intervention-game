using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;
using UnityEngine.UI;

[Serializable]
public class SelectedMediaData
{
    public string path;
    public NativeGallery.MediaType mediaType;
}

public class PickImageOrVideo : MonoBehaviour
{
    private const int MaxMediaCount = 3;

    public Sprite[] selectedImages = new Sprite[MaxMediaCount];
    public string[] selectedVideoPaths = new string[MaxMediaCount];
    public SelectedMediaData[] selectedMedia = new SelectedMediaData[MaxMediaCount];
    public Image[] imageDisplays = new Image[MaxMediaCount];
    public VideoPlayer[] videoPlayers = new VideoPlayer[MaxMediaCount];

    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {

    }

    public void PickMedia()
    {
        // Don't attempt to pick media from Gallery/Photos if
        // another media pick operation is already in progress
        if (NativeGallery.IsMediaPickerBusy())
            return;

        // Only allow image selection (disable video selection temporarily)
        if (NativeGallery.CanSelectMultipleMediaTypesFromGallery())
        {
            NativeGallery.GetImagesFromGallery((paths) =>
            {
                LoadSelectedMedia(paths);
            }, "Select up to 3 images");
            return;
        }

        NativeGallery.GetImageFromGallery((path) =>
        {
            if (string.IsNullOrEmpty(path))
            {
                ClearSelectedMedia();
                return;
            }

            LoadSelectedMedia(new[] { path });
        }, "Select an image");
    }

    public void LoadSelectedMedia(string[] paths)
    {
        ClearSelectedMedia();

        if (paths == null || paths.Length == 0)
            return;

        if (paths.Length > MaxMediaCount)
            Debug.LogWarning("Only the first " + MaxMediaCount + " selected media items will be used.");

        int mediaCount = Mathf.Min(paths.Length, MaxMediaCount);
        for (int index = 0; index < mediaCount; index++)
        {
            string path = paths[index];
            if (string.IsNullOrEmpty(path))
                continue;

            // Only allow images (disable video handling temporarily)
            NativeGallery.MediaType mediaType = NativeGallery.MediaType.Image;
            selectedMedia[index] = new SelectedMediaData
            {
                path = path,
                mediaType = mediaType
            };

            Debug.Log("Picked image: " + path);
            selectedImages[index] = LoadImageAtPath(path);
            DisplayImageAtSlot(index);

            /*
            // Video handling code (disabled)
            switch (mediaType)
            {
                case NativeGallery.MediaType.Image:
                    Debug.Log("Picked image: " + path);
                    selectedImages[index] = LoadImageAtPath(path);
                    DisplayImageAtSlot(index);
                    break;
                case NativeGallery.MediaType.Video:
                    Debug.Log("Picked video: " + path);
                    selectedVideoPaths[index] = path;
                    DisplayVideoAtSlot(index);
                    break;
                default:
                    selectedMedia[index] = null;
                    Debug.Log("Probably picked something else: " + path);
                    break;
            }
            */
        }
    }

    public void DisplaySelectedMedia()
    {
        for (int index = 0; index < MaxMediaCount; index++)
        {
            if (selectedMedia[index] == null)
            {
                ClearDisplaySlot(index);
                continue;
            }

            // Only display images (disable video display temporarily)
            if (selectedMedia[index].mediaType == NativeGallery.MediaType.Image)
            {
                DisplayImageAtSlot(index);
            }
            else
            {
                ClearDisplaySlot(index);
            }

            /*
            switch (selectedMedia[index].mediaType)
            {
                case NativeGallery.MediaType.Image:
                    DisplayImageAtSlot(index);
                    break;
                case NativeGallery.MediaType.Video:
                    DisplayVideoAtSlot(index);
                    break;
                default:
                    ClearDisplaySlot(index);
                    break;
            }
            */
        }
    }

    public void DisplayImageAtSlot(int index)
    {
        if (index < 0 || index >= MaxMediaCount)
            return;

        bool hasImage = selectedImages[index] != null;

        if (index < imageDisplays.Length && imageDisplays[index] != null)
        {
            imageDisplays[index].sprite = selectedImages[index];
            imageDisplays[index].gameObject.SetActive(hasImage);
        }

        if (index < videoPlayers.Length && videoPlayers[index] != null)
        {
            videoPlayers[index].Stop();
            videoPlayers[index].clip = null;
            videoPlayers[index].url = string.Empty;
            videoPlayers[index].gameObject.SetActive(false);
        }
    }

    public void DisplayVideoAtSlot(int index)
    {
        if (index < 0 || index >= MaxMediaCount)
            return;

        bool hasVideo = !string.IsNullOrEmpty(selectedVideoPaths[index]);

        if (index < imageDisplays.Length && imageDisplays[index] != null)
        {
            imageDisplays[index].sprite = null;
            imageDisplays[index].gameObject.SetActive(false);
        }

        if (index >= videoPlayers.Length || videoPlayers[index] == null)
            return;

        videoPlayers[index].Stop();
        videoPlayers[index].clip = null;
        videoPlayers[index].source = VideoSource.Url;
        videoPlayers[index].url = selectedVideoPaths[index] ?? string.Empty;
        videoPlayers[index].gameObject.SetActive(hasVideo);

        if (hasVideo)
            videoPlayers[index].Prepare();
    }

    public SelectedMediaData[] GetSelectedMedia()
    {
        List<SelectedMediaData> mediaToUpload = new List<SelectedMediaData>(MaxMediaCount);

        for (int index = 0; index < selectedMedia.Length; index++)
        {
            if (selectedMedia[index] != null)
                mediaToUpload.Add(selectedMedia[index]);
        }

        return mediaToUpload.ToArray();
    }

    public void UploadSelectedMedia()
    {
        SelectedMediaData[] mediaToUpload = GetSelectedMedia();
        Debug.Log("Selected media count for upload: " + mediaToUpload.Length);
    }

    public void ClearSelectedMedia()
    {
        for (int index = 0; index < MaxMediaCount; index++)
        {
            selectedImages[index] = null;
            selectedVideoPaths[index] = null;
            selectedMedia[index] = null;
            ClearDisplaySlot(index);
        }
    }

    private void ClearDisplaySlot(int index)
    {
        if (index < imageDisplays.Length && imageDisplays[index] != null)
        {
            imageDisplays[index].sprite = null;
            imageDisplays[index].gameObject.SetActive(false);
        }

        if (index < videoPlayers.Length && videoPlayers[index] != null)
        {
            videoPlayers[index].Stop();
            videoPlayers[index].clip = null;
            videoPlayers[index].url = string.Empty;
            videoPlayers[index].gameObject.SetActive(false);
        }
    }

    public Sprite LoadImageAtPath(string path)
    {
        Texture2D texture = NativeGallery.LoadImageAtPath(path, 512);
        if (texture == null)
            return null;
        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.zero);
    }
}
