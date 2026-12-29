using UnityEngine;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Linq;
using TMPro;


public class DraggableButtonBase : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
  public LevelBehaviour parent;
  protected Vector2 originalPosition;
  protected Vector2 originalSize;
  protected Transform originalParent;
  protected int originalSiblingIndex;
  protected Vector3 originalLocalScale;
  protected float dragStartTime;
  protected Vector2 dragOffset;
  protected Canvas dragCanvas;
  protected Camera dragCamera;
  protected Quaternion originalLocalRotation;
  protected Vector2 originalAnchorMin;
  protected Vector2 originalAnchorMax;
  protected Vector2 originalPivot;

  protected static readonly string[] SlotNames = new[] { "a", "b", "c" };

  protected static DraggableButtonBase activeDraggable = null;
  public static bool IsDragging => activeDraggable != null;
  protected bool IsActiveDragOwner => activeDraggable == this;

  protected RectTransform RT => GetComponent<RectTransform>();
  protected Image Img => GetComponent<Image>();
  protected bool IsSlot => GetComponent<Button>() == null;

  protected static string GetSpriteName(Sprite sprite)
  {
    return sprite != null ? sprite.name : string.Empty;
  }

  protected static void SetImageState(Image image, Sprite sprite)
  {
    if (image == null) return;

    image.sprite = sprite;
    image.enabled = sprite != null;
    image.color = sprite != null ? Color.white : Color.clear;
  }

  protected static T EnsureComponent<T>(GameObject target) where T : Component
  {
    if (target == null) return null;

    var component = target.GetComponent<T>();
    if (component == null)
    {
      component = target.AddComponent<T>();
    }

    return component;
  }

  protected virtual Vector3? GetDragScaleOverride()
  {
    return IsSlot ? new Vector3(0.3f, 0.3f, 0.3f) : (Vector3?)null;
  }

  protected void RestoreTransformState()
  {
    var rt = RT;
    if (rt == null || originalParent == null) return;

    rt.SetParent(originalParent, true);
    rt.SetSiblingIndex(originalSiblingIndex);
    rt.localScale = originalLocalScale;
    rt.localRotation = originalLocalRotation;
    rt.sizeDelta = originalSize;
    rt.anchoredPosition = originalPosition;
    rt.anchorMin = originalAnchorMin;
    rt.anchorMax = originalAnchorMax;
    rt.pivot = originalPivot;
  }

  protected virtual void OnDragCancelled() { }

  protected void CancelActiveDrag(bool isInterruption)
  {
    if (activeDraggable != this) return;

    RestoreTransformState();
    activeDraggable = null;
    dragCanvas = null;
    dragCamera = null;

    if (isInterruption) OnDragCancelled();
  }

  public static void CancelCurrentDrag()
  {
    if (activeDraggable == null) return;
    activeDraggable.CancelActiveDrag(true);
  }

  public virtual void OnBeginDrag(PointerEventData eventData)
  {
    if (activeDraggable != null) return;
    activeDraggable = this;
    dragStartTime = Time.time;

    var rt = RT;
    originalPosition = rt.anchoredPosition;
    originalSize = rt.sizeDelta;
    originalParent = rt.parent;
    originalSiblingIndex = rt.GetSiblingIndex();
    originalLocalScale = rt.localScale;
    originalLocalRotation = rt.localRotation;
    originalAnchorMin = rt.anchorMin;
    originalAnchorMax = rt.anchorMax;
    originalPivot = rt.pivot;

    dragCanvas = rt.GetComponentInParent<Canvas>();
    if (dragCanvas != null)
    {
      while (dragCanvas.transform.parent != null)
      {
        var parentCanvas = dragCanvas.transform.parent.GetComponentInParent<Canvas>();
        if (parentCanvas != null) dragCanvas = parentCanvas;
        else break;
      }

      dragCamera = dragCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : dragCanvas.worldCamera;
      var canvasRT = dragCanvas.transform as RectTransform;

      Vector2 pointerLocal;
      RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRT, eventData.position, dragCamera, out pointerLocal);

      Vector2 objScreenPos = RectTransformUtility.WorldToScreenPoint(dragCamera, rt.position);
      Vector2 objLocal;
      RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRT, objScreenPos, dragCamera, out objLocal);

      dragOffset = objLocal - pointerLocal;

      rt.SetParent(dragCanvas.transform, true);
      rt.localRotation = Quaternion.identity;
      rt.SetAsLastSibling();

      var dragScaleOverride = GetDragScaleOverride();
      if (dragScaleOverride.HasValue)
      {
        rt.localScale = dragScaleOverride.Value;
      }
    }
  }

  public virtual void OnDrag(PointerEventData eventData)
  {
    if (activeDraggable != this) return;
    var rt = RT;
    var canvasRT = (dragCanvas != null ? dragCanvas.transform : rt.parent) as RectTransform;
    Vector2 localPoint;
    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRT, eventData.position, dragCamera, out localPoint))
    {
      rt.localPosition = new Vector3((localPoint + dragOffset).x, (localPoint + dragOffset).y, 0f);
    }
  }

  public virtual void OnEndDrag(PointerEventData eventData)
  {
    CancelActiveDrag(false);
  }

  protected void OnDisable()
  {
    CancelActiveDrag(true);
  }

  protected void OnApplicationFocus(bool hasFocus)
  {
    if (!hasFocus)
    {
      CancelActiveDrag(true);
    }
  }

  protected void OnApplicationPause(bool pauseStatus)
  {
    if (pauseStatus)
    {
      CancelActiveDrag(true);
    }
  }
}

public class DraggableButtonOR_Radical : DraggableButtonBase
{
  new public OR_Radical parent;

  protected override Vector3? GetDragScaleOverride()
  {
    return IsSlot ? new Vector3(0.8f, 0.8f, 0.8f) : (Vector3?)null;
  }

  protected IEnumerable<Button> GetOptionButtons()
  {
    if (parent == null) return Enumerable.Empty<Button>();
    return new[] { parent.Btn_1, parent.Btn_2, parent.Btn_3, parent.Btn_4 }.Where(btn => btn != null);
  }

  protected IEnumerable<Button> GetActiveOptionButtons()
  {
    return GetOptionButtons().Where(btn => btn.gameObject.activeSelf);
  }

  protected void SetSlotDragEnabled(bool isEnabled)
  {
    var dragComp = GetComponent<DraggableButtonOR_Radical>();
    if (dragComp != null) dragComp.enabled = isEnabled;
  }

  protected Button FindOptionButtonBySpriteName(string spriteName)
  {
    if (string.IsNullOrEmpty(spriteName) || parent == null) return null;

    foreach (var btn in GetOptionButtons())
    {
      var img = btn.GetComponent<Image>();
      if (img != null && img.sprite != null && img.sprite.name == spriteName)
      {
        return btn;
      }
    }

    return null;
  }

  protected void SetOptionButtonVisible(Button button, bool isVisible)
  {
    if (button == null) return;

    button.enabled = isVisible;
    button.interactable = isVisible;

    var img = button.GetComponent<Image>();
    if (img != null)
    {
      img.color = isVisible ? Color.white : Color.clear;
      img.enabled = isVisible;
    }

    var dragComp = button.GetComponent<DraggableButtonOR_Radical>();
    if (dragComp != null)
    {
      dragComp.enabled = isVisible;
    }
  }

  protected void RestoreOtherOptionButtons(Sprite targetSprite, Button excludedButton)
  {
    foreach (var btn in GetOptionButtons())
    {
      if (btn == excludedButton)
      {
        continue;
      }

      var img = btn.GetComponent<Image>();
      if (img != null && img.sprite != targetSprite)
      {
        img.color = new Color(img.color.r, img.color.g, img.color.b, 1f);
      }
    }
  }

  protected void NormalizeEmptyOptionButtons()
  {
    foreach (var btn in GetOptionButtons())
    {
      var img = btn.GetComponent<Image>();
      if (img != null && img.sprite == null)
      {
        img.color = Color.clear;
      }
    }
  }

  protected Button FindOptionButtonUnderPointer(PointerEventData eventData)
  {
    foreach (var btn in GetActiveOptionButtons())
    {
      var btnRect = btn.GetComponent<RectTransform>();
      if (btnRect != null && RectTransformUtility.RectangleContainsScreenPoint(btnRect, eventData.position, dragCamera))
      {
        return btn;
      }
    }

    return null;
  }

  protected void EnableSlotDrag(GameObject slot)
  {
    var dragComp = EnsureComponent<DraggableButtonOR_Radical>(slot);
    if (dragComp == null) return;

    dragComp.parent = parent;
    dragComp.enabled = true;
  }

  protected void SwapSlotWithButton(Button button, Image draggedImg)
  {
    var btnImg = button.GetComponent<Image>();
    if (btnImg == null) return;

    var slotSprite = draggedImg.sprite;
    var btnSprite = btnImg.sprite;
    parent.RecordDragOperation(GetSpriteName(slotSprite), GetSpriteName(btnSprite), dragStartTime);

    var slotSourceButton = FindOptionButtonBySpriteName(GetSpriteName(slotSprite));
    if (slotSourceButton != null) SetOptionButtonVisible(slotSourceButton, true);

    var targetButton = FindOptionButtonBySpriteName(GetSpriteName(btnSprite));
    if (targetButton != null) SetOptionButtonVisible(targetButton, false);

    SetImageState(draggedImg, btnSprite);
    SetSlotDragEnabled(btnSprite != null);
    parent.currentSelectedButton = button;
    RestoreOtherOptionButtons(btnImg.sprite, button);
  }

  public override void OnEndDrag(PointerEventData eventData)
  {
    if (parent != null && parent.currentActiveBox != null)
    {
      var aGo = parent.currentActiveBox.transform.Find("A")?.gameObject;
      var draggedImg = Img;
      if (aGo != null && RectTransformUtility.RectangleContainsScreenPoint(aGo.GetComponent<RectTransform>(), eventData.position, dragCamera))
      {
        if (draggedImg != null && draggedImg.sprite != null)
        {
          parent.RecordDragOperation(draggedImg.sprite.name, "A", dragStartTime);

          var aImg = aGo.GetComponent<Image>();
          var previousSlotSprite = aImg != null ? aImg.sprite : null;

          if (parent.currentSelectedButton != null)
          {
            var prevImg = parent.currentSelectedButton.GetComponent<Image>();
            if (prevImg != null)
            {
              if (previousSlotSprite != null && parent.currentSelectedButton != GetComponent<Button>())
              {
                var previousButton = FindOptionButtonBySpriteName(previousSlotSprite.name);
                if (previousButton != null)
                {
                  SetOptionButtonVisible(previousButton, true);
                }
              }
              else
              {
                prevImg.color = Color.white;
              }
            }
          }

          parent.setImage(aGo, draggedImg.sprite.name);
          var currentButton = GetComponent<Button>();
          SetOptionButtonVisible(currentButton, false);
          parent.currentSelectedButton = currentButton;
          EnableSlotDrag(aGo);

          if (aImg != null)
          {
            RestoreOtherOptionButtons(aImg.sprite, parent.currentSelectedButton);
          }
        }
      }
      else if (IsSlot && draggedImg != null && draggedImg.sprite != null)
      {
        var btn = FindOptionButtonUnderPointer(eventData);
        if (btn != null) SwapSlotWithButton(btn, draggedImg);
      }
    }

    NormalizeEmptyOptionButtons();

    base.OnEndDrag(eventData);
  }
}

public class DraggableButtonOPC_2_Pick : DraggableButtonBase
{
  new public OPC_2_Pick parent;

  public override void OnEndDrag(PointerEventData eventData)
  {
    if (parent != null && parent.currentActiveBox != null)
    {
      var aGo = parent.currentActiveBox.transform.Find("A")?.gameObject;
      if (aGo != null && RectTransformUtility.RectangleContainsScreenPoint(aGo.GetComponent<RectTransform>(), eventData.position, eventData.pressEventCamera))
      {
        var draggedImg = Img;
        if (draggedImg != null && draggedImg.sprite != null)
        {
          // Record the drag operation with time
          string buttonName = draggedImg.sprite.name;
          parent.RecordDragOperation(buttonName, "A", dragStartTime);

          if (parent.currentSelectedButton != null)
          {
            var prevImg = parent.currentSelectedButton.GetComponent<Image>();
            if (prevImg != null) prevImg.color = new Color(prevImg.color.r, prevImg.color.g, prevImg.color.b, 1f);
          }

          parent.setImage(aGo, draggedImg.sprite.name);
          draggedImg.color = new Color(draggedImg.color.r, draggedImg.color.g, draggedImg.color.b, 0f);
          parent.currentSelectedButton = GetComponent<Button>();

          var aImg = aGo.GetComponent<Image>();
          if (aImg != null)
          {
            var targetSprite = aImg.sprite;
            foreach (var btn in new[] { parent.Btn_1, parent.Btn_2, parent.Btn_3 })
            {
              if (btn != null && btn != parent.currentSelectedButton)
              {
                var img = btn.GetComponent<Image>();
                if (img != null && img.sprite != targetSprite)
                {
                  img.color = new Color(img.color.r, img.color.g, img.color.b, 1f);
                }
              }
            }
          }
        }
      }
    }

    base.OnEndDrag(eventData);
  }
}


public class DraggableButtonSX_Order : DraggableButtonBase
{
  new public SX_Order parent;
  protected bool wasInSlot;

  protected Transform FindAnswerSlotUnderPointer(PointerEventData eventData)
  {
    if (parent == null || parent.answerBox == null) return null;
    foreach (Transform slot in parent.answerBox.transform)
    {
      var slotRT = slot.GetComponent<RectTransform>();
      if (slotRT != null && RectTransformUtility.RectangleContainsScreenPoint(slotRT, eventData.position, eventData.pressEventCamera))
      {
        return slot;
      }
    }
    return null;
  }

  protected bool IsInAnswerSlot()
  {
    if (parent == null || parent.answerBox == null) return false;
    Transform p = transform.parent;
    while (p != null)
    {
      if (p == parent.answerBox.transform) return true;
      p = p.parent;
    }
    return false;
  }

  protected string GetMyText()
  {
    var tmp = GetComponentInChildren<TextMeshProUGUI>();
    return tmp != null ? tmp.text : "";
  }

  /// <summary>
  /// Find the button child inside an answer slot (if any).
  /// </summary>
  protected GameObject GetSlotButton(Transform slot)
  {
    if (slot == null) return null;
    foreach (Transform child in slot)
    {
      // The instantiated button has a DraggableButtonSX_Order component
      if (child.GetComponent<DraggableButtonSX_Order>() != null)
        return child.gameObject;
    }
    return null;
  }

  protected string GetSlotText(Transform slot)
  {
    var btn = GetSlotButton(slot);
    if (btn == null) return "";
    var tmp = btn.GetComponentInChildren<TextMeshProUGUI>();
    return tmp != null ? tmp.text : "";
  }

  protected bool IsSlotEmpty(Transform slot)
  {
    return GetSlotButton(slot) == null;
  }

  /// <summary>
  /// Get the correct prefab for a word based on length.
  /// </summary>
  protected GameObject GetPrefabForWord(string word)
  {
    switch (word.Length)
    {
      case 1: return parent.oneWordBtn.gameObject;
      case 2: return parent.twoWordBtn.gameObject;
      case 3: return parent.threeWordBtn.gameObject;
      default: return parent.fourWordBtn.gameObject;
    }
  }

  /// <summary>
  /// Instantiate a visible button inside an answer slot.
  /// </summary>
  protected GameObject PlaceButtonInSlot(Transform slot, string word)
  {
    // Remove any existing button in the slot
    ClearSlotButton(slot);

    GameObject prefab = GetPrefabForWord(word);
    GameObject btnObj = Instantiate(prefab, slot);
    var textComp = btnObj.GetComponentInChildren<TextMeshProUGUI>();
    if (textComp != null) textComp.text = word;

    // Center in slot but keep original prefab size
    var btnRT = btnObj.GetComponent<RectTransform>();
    if (btnRT != null)
    {
      btnRT.anchorMin = new Vector2(0.5f, 0.5f);
      btnRT.anchorMax = new Vector2(0.5f, 0.5f);
      btnRT.localPosition = Vector3.zero;
      btnRT.localScale = Vector3.one;
      // sizeDelta is inherited from the prefab, so we don't change it
    }

    // Add draggable component so it can be dragged from the slot
    var db = btnObj.GetComponent<DraggableButtonSX_Order>();
    if (db == null) db = btnObj.AddComponent<DraggableButtonSX_Order>();
    db.parent = parent;

    // Remove Button click handler (we only want drag)
    var button = btnObj.GetComponent<Button>();
    if (button != null) button.onClick.RemoveAllListeners();

    return btnObj;
  }

  protected void ClearSlotButton(Transform slot)
  {
    if (slot == null) return;
    var existing = GetSlotButton(slot);
    if (existing != null) Destroy(existing);
  }

  /// <summary>
  /// Re-activate the matching hidden grass button, or create one if not found.
  /// </summary>
  protected void ReturnWordToGrass(string word)
  {
    foreach (Transform child in parent.grassQuestionBox.transform)
    {
      if (child.gameObject == parent.prefix) continue;
      if (!child.gameObject.activeSelf)
      {
        var childTMP = child.GetComponentInChildren<TextMeshProUGUI>();
        if (childTMP != null && childTMP.text == word)
        {
          child.gameObject.SetActive(true);
          return;
        }
      }
    }
  }

  /// <summary>
  /// Find which answer slot this button lives in (direct parent).
  /// </summary>
  protected Transform GetParentSlot()
  {
    if (parent == null || parent.answerBox == null) return null;
    Transform p = transform.parent;
    while (p != null)
    {
      if (p.parent == parent.answerBox.transform) return p;
      p = p.parent;
    }
    return null;
  }

  public override void OnBeginDrag(PointerEventData eventData)
  {
    if (IsDragging && !IsActiveDragOwner) return;
    wasInSlot = IsInAnswerSlot();
    base.OnBeginDrag(eventData);
  }

  public override void OnEndDrag(PointerEventData eventData)
  {
    if (!IsActiveDragOwner) return;

    if (parent == null)
    {
      base.OnEndDrag(eventData);
      return;
    }

    var targetSlot = FindAnswerSlotUnderPointer(eventData);
    string myText = GetMyText();

    if (targetSlot != null && !string.IsNullOrEmpty(myText))
    {
      int targetIndex = targetSlot.GetSiblingIndex();

      if (wasInSlot)
      {
        // Restore position first so we can find the source slot
        base.OnEndDrag(eventData);
        Transform sourceSlot = GetParentSlot();

        if (sourceSlot != null && sourceSlot != targetSlot)
        {
          string targetText = GetSlotText(targetSlot);

          // Remove both slot buttons
          ClearSlotButton(sourceSlot);
          ClearSlotButton(targetSlot);

          // Place my text into target slot
          PlaceButtonInSlot(targetSlot, myText);

          // If target had a word, place it in source slot
          if (!string.IsNullOrEmpty(targetText))
          {
            PlaceButtonInSlot(sourceSlot, targetText);
          }

          int sourceIndex = sourceSlot.GetSiblingIndex();
          parent.RecordDragOperation(myText, $"slot{sourceIndex}<->slot{targetIndex}", dragStartTime, true, targetText);
        }
        // If dropped on same slot, do nothing (already restored)
        return;
      }
      else
      {
        // Dragging from grassQuestionBox to an answer slot
        if (IsSlotEmpty(targetSlot))
        {
          // Place into empty slot
          PlaceButtonInSlot(targetSlot, myText);
          parent.RecordDragOperation(myText, $"slot{targetIndex}", dragStartTime);
          base.OnEndDrag(eventData);
          gameObject.SetActive(false);
          return;
        }
        else
        {
          // Slot occupied — swap: return slot word to grass, place ours
          string occupiedText = GetSlotText(targetSlot);
          ReturnWordToGrass(occupiedText);

          ClearSlotButton(targetSlot);
          PlaceButtonInSlot(targetSlot, myText);

          parent.RecordDragOperation(myText, $"slot{targetIndex}", dragStartTime);
          base.OnEndDrag(eventData);
          gameObject.SetActive(false);
          return;
        }
      }
    }
    else if (wasInSlot && targetSlot == null)
    {
      // Dragging from answer slot back to grass area
      base.OnEndDrag(eventData);
      Transform sourceSlot = GetParentSlot();

      if (sourceSlot != null)
      {
        ReturnWordToGrass(myText);
        ClearSlotButton(sourceSlot);

        int sourceIndex = sourceSlot.GetSiblingIndex();
        parent.RecordDragOperation(myText, $"slot{sourceIndex}->grass", dragStartTime);
      }
      return;
    }

    base.OnEndDrag(eventData);
  }
}

public class DraggableButtonOR_Sub : DraggableButtonBase
{
  new public OR_Sub parent;
  protected string sourceSlotName;
  protected GameObject sourceSlotImageGo;

  protected IEnumerable<Button> GetOptionButtons()
  {
    if (parent == null) return Enumerable.Empty<Button>();
    return new[] { parent.Btn_1, parent.Btn_2, parent.Btn_3, parent.Btn_4 }.Where(btn => btn != null);
  }

  protected IEnumerable<Button> GetActiveOptionButtons()
  {
    return GetOptionButtons().Where(btn => btn.gameObject.activeSelf);
  }

  protected Button FindOptionButtonUnderPointer(PointerEventData eventData)
  {
    foreach (var btn in GetActiveOptionButtons())
    {
      var btnRect = btn.GetComponent<RectTransform>();
      if (btnRect != null && RectTransformUtility.RectangleContainsScreenPoint(btnRect, eventData.position, dragCamera))
      {
        return btn;
      }
    }

    return null;
  }

  protected override void OnDragCancelled()
  {
    ResetSourceState();
  }

  protected GameObject FindSlotImageGo(GameObject box, string slotName)
  {
    if (box == null) return null;
    return box.transform.Find(slotName)?.Find("Image")?.gameObject
        ?? box.transform.Find("side")?.Find(slotName)?.Find("Image")?.gameObject;
  }

  protected void ResetSourceState()
  {
    sourceSlotName = null;
    sourceSlotImageGo = null;
  }

  protected void RefreshAfterDrop()
  {
    if (parent != null && parent.numOptions > 0)
    {
      ValidateImageAccounting();
      EnsureVisibleSpritesAreEnabled();
    }
  }

  protected void RefreshButtonVisibility()
  {
    UpdateOptionButtonsVisibility(CollectSlotSpritesAfterSwap());
  }

  protected List<Sprite> CollectSlotSpritesAfterSwap()
  {
    var slotSprites = new List<Sprite>();
    foreach (var n in SlotNames)
    {
      Image slotImg = null;
      if (n == sourceSlotName && sourceSlotImageGo != null)
      {
        slotImg = sourceSlotImageGo.GetComponent<Image>();
      }
      else
      {
        var t = parent.currentActiveBox.transform.Find(n)?.Find("Image")
            ?? parent.currentActiveBox.transform.Find("side")?.Find(n)?.Find("Image");
        slotImg = t?.GetComponent<Image>();
      }
      if (slotImg != null && slotImg.sprite != null) slotSprites.Add(slotImg.sprite);
    }
    return slotSprites;
  }

  protected IEnumerable<GameObject> GetSlotImageObjects()
  {
    if (parent == null || parent.currentActiveBox == null)
    {
      yield break;
    }

    foreach (var name in SlotNames)
    {
      var imgGo = FindSlotImageGo(parent.currentActiveBox, name);
      if (imgGo != null)
      {
        yield return imgGo;
      }
    }
  }

  protected void UpdateOptionButtonsVisibility(List<Sprite> slotSprites)
  {
    foreach (var btn in GetOptionButtons())
    {
      var img = btn.GetComponent<Image>();
      if (img == null) continue;
      var drag = btn.GetComponent<DraggableButtonOR_Sub>();
      bool inSlot = img.sprite != null && slotSprites.Contains(img.sprite);
      img.color = new Color(img.color.r, img.color.g, img.color.b, inSlot ? 0f : 1f);
      if (drag != null) drag.enabled = !inSlot;
    }
  }

  protected void ValidateImageAccounting()
  {
    var slotSprites = new HashSet<Sprite>();
    var slotSpriteList = new List<Sprite>();
    foreach (var imgGo in GetSlotImageObjects())
    {
      var img = imgGo.GetComponent<Image>();
      if (img != null && img.sprite != null)
      {
        slotSprites.Add(img.sprite);
        slotSpriteList.Add(img.sprite);
      }
    }

    var buttonSprites = new HashSet<Sprite>();
    var buttonSpriteList = new List<Sprite>();
    foreach (var btn in GetActiveOptionButtons())
    {
      var img = btn.GetComponent<Image>();
      if (img != null && img.sprite != null)
      {
        buttonSprites.Add(img.sprite);
        buttonSpriteList.Add(img.sprite);
      }
    }

    var allSprites = new HashSet<Sprite>(slotSprites);
    allSprites.UnionWith(buttonSprites);
    var intersection = new HashSet<Sprite>(slotSprites);
    intersection.IntersectWith(buttonSprites);

    var duplicateNames = slotSpriteList
        .Concat(buttonSpriteList)
        .GroupBy(sprite => sprite)
        .Where(group => group.Count() > 1)
        .Select(group => group.Key != null ? group.Key.name : "null")
        .ToList();

    if (allSprites.Count != parent.numOptions || intersection.Count > 0 || duplicateNames.Count > 0)
    {
      Debug.LogWarning($"OR_Sub: Image validation failed. Expected {parent.numOptions} unique images, found {allSprites.Count}. Overlapping images: {string.Join(", ", intersection.Select(sprite => sprite.name))}. Duplicate images: {string.Join(", ", duplicateNames)}. Slots: {string.Join(", ", slotSpriteList.Select(sprite => sprite.name))}, Buttons: {string.Join(", ", buttonSpriteList.Select(sprite => sprite.name))}");
    }
  }

  protected void EnsureVisibleSpritesAreEnabled()
  {
    foreach (var imgGo in GetSlotImageObjects())
    {
      var img = imgGo.GetComponent<Image>();
      if (img != null && img.sprite != null)
      {
        SetImageState(img, img.sprite);
      }
    }

    foreach (var btn in GetActiveOptionButtons())
    {
      var img = btn.GetComponent<Image>();
      if (img != null && img.sprite != null)
      {
        SetImageState(img, img.sprite);
      }
    }
  }

  protected void EnableSlotDrag(GameObject slotImage)
  {
    var drag = EnsureComponent<DraggableButtonOR_Sub>(slotImage);
    if (drag == null) return;

    drag.parent = parent;
    drag.enabled = true;
  }

  public override void OnBeginDrag(PointerEventData eventData)
  {
    if (Img == null || Img.sprite == null) return;

    ResetSourceState();
    if (IsSlot && parent != null && parent.currentActiveBox != null)
    {
      foreach (var name in SlotNames)
      {
        var imgGo = FindSlotImageGo(parent.currentActiveBox, name);
        if (imgGo != null && imgGo == gameObject)
        {
          sourceSlotName = name;
          sourceSlotImageGo = imgGo;
          break;
        }
      }
    }

    base.OnBeginDrag(eventData);
  }

  public override void OnEndDrag(PointerEventData eventData)
  {
    if (!IsActiveDragOwner) return;

    if (parent == null || parent.currentActiveBox == null)
    {
      ResetSourceState();
      base.OnEndDrag(eventData);
      return;
    }

    var draggedImg = Img;
    bool handled = false;

    GameObject targetImgGo = null;
    string targetName = null;
    foreach (var name in SlotNames)
    {
      if (name == sourceSlotName) continue;
      var candidate = FindSlotImageGo(parent.currentActiveBox, name);
      if (candidate != null && RectTransformUtility.RectangleContainsScreenPoint(candidate.GetComponent<RectTransform>(), eventData.position, dragCamera))
      {
        targetImgGo = candidate;
        targetName = name;
        break;
      }
    }

    if (targetImgGo != null && draggedImg != null && draggedImg.sprite != null)
    {
      if (parent.currentSelectedButton != null)
      {
        var prevImg = parent.currentSelectedButton.GetComponent<Image>();
        if (prevImg != null) prevImg.color = new Color(prevImg.color.r, prevImg.color.g, prevImg.color.b, 1f);
        var prevDrag = parent.currentSelectedButton.GetComponent<DraggableButtonOR_Sub>();
        if (prevDrag != null) prevDrag.enabled = true;
      }

      if (IsSlot && sourceSlotImageGo != null)
      {
        var sourceImgComp = sourceSlotImageGo.GetComponent<Image>();
        var targetImgComp = targetImgGo.GetComponent<Image>();

        Sprite sourceSprite = draggedImg.sprite;
        Sprite targetSprite = targetImgComp != null ? targetImgComp.sprite : null;

        string sourceName = sourceSprite != null ? sourceSprite.name : sourceSlotName;
        string targetSpriteName = targetSprite != null ? targetSprite.name : targetName;
        parent.RecordDragOperation(sourceName, targetSpriteName, dragStartTime);

        SetImageState(targetImgComp, sourceSprite);
        SetImageState(sourceImgComp, targetSprite);
        EnableSlotDrag(targetImgGo);
        EnableSlotDrag(sourceSlotImageGo);
        RefreshButtonVisibility();
        handled = true;
      }
      else
      {
        var spriteName = draggedImg.sprite.name;
        var targetImgComp = targetImgGo.GetComponent<Image>();
        var replacedSprite = targetImgComp != null ? targetImgComp.sprite : null;
        parent.RecordDragOperation(spriteName, replacedSprite != null ? replacedSprite.name : targetName, dragStartTime);

        parent.setImage(targetImgGo, spriteName);

        if (!IsSlot)
        {
          var currDrag = GetComponent<DraggableButtonOR_Sub>();
          if (replacedSprite != null)
          {
            SetImageState(draggedImg, replacedSprite);
            if (currDrag != null) currDrag.enabled = true;
          }
          else
          {
            SetImageState(draggedImg, null);
            if (currDrag != null) currDrag.enabled = false;
          }
          parent.currentSelectedButton = GetComponent<Button>();
        }

        RefreshButtonVisibility();
        handled = true;
      }
    }

    if (!handled && IsSlot && draggedImg != null && draggedImg.sprite != null)
    {
      var btn = FindOptionButtonUnderPointer(eventData);
      if (btn != null)
      {
        var btnImg = btn.GetComponent<Image>();
        if (btnImg != null)
        {
          Sprite slotSprite = draggedImg.sprite;
          Sprite buttonSprite = btnImg.sprite;
          SetImageState(btnImg, slotSprite);
          SetImageState(draggedImg, buttonSprite);

          var btnDrag = btn.GetComponent<DraggableButtonOR_Sub>();
          if (btnDrag != null) btnDrag.enabled = true;

          parent.RecordDragOperation(GetSpriteName(btnImg.sprite), btn.name, dragStartTime);

          RefreshButtonVisibility();
          handled = true;
        }
      }
    }

    ResetSourceState();
    RefreshAfterDrop();

    base.OnEndDrag(eventData);
  }
}