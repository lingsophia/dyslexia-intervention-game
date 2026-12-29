using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

[RequireComponent(typeof(Button), typeof(Image))]
public class AnimatedStageButton : MonoBehaviour
{
    [Header("Animation Frames")]
    [Tooltip("Drop frame_00 through frame_10 here. If empty, automatically loads from Resources/Game_Btns/Island1_Anim.")]
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float frameDelay = 0.1f;

    [Header("Behavior")]
    [Tooltip("Reset back to frame_00 when animation finishes.")]
    [SerializeField] private bool resetToFirstFrame = true;
    [Tooltip("Disable button clicks while the animation is actively playing.")]
    [SerializeField] private bool disableInteractionWhilePlaying = true;

    [Header("Completion Event (for Stage Transition)")]
    [Tooltip("Hook called automatically when animation finishes.")]
    public UnityEvent onAnimationComplete;

    private Image targetImage;
    private Button targetButton;
    private Coroutine playCoroutine;
    private bool isPlaying = false;

    private void Awake()
    {
        targetImage = GetComponent<Image>();
        targetButton = GetComponent<Button>();

        // Auto-load from Resources if not assigned in Inspector
        if (frames == null || frames.Length == 0)
        {
            frames = Resources.LoadAll<Sprite>("Game_Btns/Island1_Anim");
        }

        if (targetImage != null)
        {
            // Allow clicks to pass through transparent pixels
            targetImage.alphaHitTestMinimumThreshold = 0.1f;

            // Ensure initial idle state displays Frame 00
            if (frames != null && frames.Length > 0 && targetImage.sprite == null)
            {
                targetImage.sprite = frames[0];
            }
        }

        if (targetButton != null)
        {
            targetButton.onClick.AddListener(PlayAnimation);
        }
    }

    private void OnDestroy()
    {
        if (targetButton != null)
        {
            targetButton.onClick.RemoveListener(PlayAnimation);
        }
    }

    public void PlayAnimation()
    {
        if (isPlaying || frames == null || frames.Length == 0) return;

        if (playCoroutine != null)
        {
            StopCoroutine(playCoroutine);
        }
        playCoroutine = StartCoroutine(PlayRoutine());
    }

    private IEnumerator PlayRoutine()
    {
        isPlaying = true;

        // isPlaying boolean guard already prevents multi-clicks
        // We do not set targetButton.interactable = false because Unity's Button
        // component automatically dims disabled buttons to 50% transparency (m_DisabledColor alpha = 0.5).

        // Play from frame 00 to frame 10
        for (int i = 0; i < frames.Length; i++)
        {
            if (targetImage != null && frames[i] != null)
            {
                targetImage.sprite = frames[i];
            }
            yield return new WaitForSecondsRealtime(frameDelay);
        }

        // Restore initial frame 00 if requested
        if (resetToFirstFrame && targetImage != null && frames.Length > 0)
        {
            targetImage.sprite = frames[0];
        }



        isPlaying = false;
        playCoroutine = null;

        // Trigger stage transition hook
        if (onAnimationComplete != null && onAnimationComplete.GetPersistentEventCount() > 0)
        {
            onAnimationComplete.Invoke();
        }
        else
        {
            // Auto-open panel based on the button GameObject's name
            Stage stage = FindObjectOfType<Stage>();
            if (stage != null)
            {
                stage.OpenPanel(gameObject.name.Trim());
            }
        }
    }
}
