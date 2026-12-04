using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Adds carousel input to the song buttons already laid out in the Unity Editor.
/// This component intentionally leaves all UI art, text, colors, and positions editable.
/// </summary>
public class SongSelectCarousel : MonoBehaviour
{
    [Header("Assign buttons in display order. If empty, the default Level buttons are found by name.")]
    [SerializeField] private Button[] songButtons = new Button[3];

    [Header("Optional Scroll View. When assigned, buttons are read from its Content children.")]
    [SerializeField] private ScrollRect songScrollRect;

    [Header("Scroll area sizing")]
    [SerializeField, Range(0.3f, 1f)] private float viewportHeightFraction = 0.56f;

    [Header("Scene to load for each button. Leave blank for Coming Soon entries.")]
    [SerializeField] private string[] sceneNames =
        { "Cradle", "Bomfunk", "Moves Like Jagger", "Funky_Prism_Echoes", "Neon_Circuit_Odyssey", "Neon_Pulse_Reverie" };

    [Header("Result labels for each song button")]
    [SerializeField] private string[] songNames =
        { "Sub Urban - Cradles", "Bomfunk MC's - Uprocking Beats", "Moves Like Jagger - Maroon 5", "Funky Prism Echoes", "Neon Circuit Odyssey", "Neon Pulse Reverie" };
    [SerializeField] private string[] modeNames = { "EASY", "NORMAL", "HARD", "HARD", "NORMAL", "EASY" };

    private static readonly string[] FallbackSceneNames =
        { "Cradle", "Bomfunk", "Moves Like Jagger", "Funky_Prism_Echoes", "Neon_Circuit_Odyssey", "Neon_Pulse_Reverie" };
    private static readonly string[] FallbackSongNames =
        { "Sub Urban - Cradles", "Bomfunk MC's - Uprocking Beats", "Moves Like Jagger - Maroon 5", "Funky Prism Echoes", "Neon Circuit Odyssey", "Neon Pulse Reverie" };
    private static readonly string[] FallbackModeNames = { "EASY", "NORMAL", "HARD", "HARD", "NORMAL", "EASY" };

    [Header("Selection animation")]
    [SerializeField] private float selectedScale = 1.08f;
    [SerializeField] private float unselectedScale = 0.88f;
    [SerializeField] private float animationSpeed = 12f;

    private static readonly string[] DefaultButtonNames = { "Level1BT", "Level2BT", "Level3BT" };
    private readonly List<Button> cards = new List<Button>();
    private readonly List<Vector3> baseScales = new List<Vector3>();
    private readonly List<RaycastResult> raycastResults = new List<RaycastResult>();
    private MainMenu mainMenu;
    private int selectedIndex;
    private bool initialized;
    private bool scrollContentPrepared;
    private bool scrollContentOverflows;
    private float nextWheelStep;
    private Vector2 lastPointerPosition;
    private bool hasPointerPosition;
    private float layoutScale = 1f;
    private float lastScrollPosition = -1f;

    private void OnEnable()
    {
        if (initialized && songScrollRect != null)
            StartCoroutine(ResetScrollPositionAfterLayout());
    }

    public void Initialize(MainMenu owner)
    {
        mainMenu = owner;
        if (initialized) return;

        CollectButtons();
        for (int i = 0; i < cards.Count; i++)
        {
            baseScales.Add(cards[i] != null ? cards[i].transform.localScale : Vector3.one);
            if (i >= 3 && cards[i] != null)
            {
                int buttonIndex = i;
                // Keep valid Inspector callbacks; add a fallback if the button has none.
                if (!HasPersistentClickHandler(cards[i]))
                    cards[i].onClick.AddListener(() => LaunchSongAt(buttonIndex));
            }
        }
        if (songScrollRect != null)
        {
            FitExistingCardsInViewport();
            lastScrollPosition = songScrollRect.verticalNormalizedPosition;
        }

        initialized = true;
    }

    private static bool HasPersistentClickHandler(Button button)
    {
        int count = button.onClick.GetPersistentEventCount();
        for (int i = 0; i < count; i++)
        {
            if (button.onClick.GetPersistentTarget(i) != null &&
                !string.IsNullOrEmpty(button.onClick.GetPersistentMethodName(i)))
                return true;
        }
        return false;
    }

    public void ResetSelectionToFirst()
    {
        if (!initialized || cards.Count == 0) return;
        selectedIndex = 0;
        if (songScrollRect == null) return;

        // Rebuild the row layout on each visit so returning from gameplay cannot reuse stale scroll bounds.
        scrollContentPrepared = false;
        FitExistingCardsInViewport();
        if (!scrollContentPrepared) return;

        songScrollRect.StopMovement();
        songScrollRect.content.anchoredPosition = new Vector2(songScrollRect.content.anchoredPosition.x, 0f);
        Canvas.ForceUpdateCanvases();
        songScrollRect.Rebuild(CanvasUpdate.PostLayout);
        songScrollRect.verticalNormalizedPosition = 1f;
        Canvas.ForceUpdateCanvases();
        songScrollRect.Rebuild(CanvasUpdate.PostLayout);
        lastScrollPosition = songScrollRect.verticalNormalizedPosition;

        if (EventSystem.current != null && cards[0].gameObject.activeInHierarchy)
            EventSystem.current.SetSelectedGameObject(cards[0].gameObject);

        StartCoroutine(ResetScrollPositionAfterLayout());
    }

    private IEnumerator ResetScrollPositionAfterLayout()
    {
        yield return null;
        if (songScrollRect == null || songScrollRect.content == null || !isActiveAndEnabled) yield break;

        Canvas.ForceUpdateCanvases();
        songScrollRect.Rebuild(CanvasUpdate.PostLayout);
        songScrollRect.StopMovement();
        Vector2 contentPosition = songScrollRect.content.anchoredPosition;
        songScrollRect.content.anchoredPosition = new Vector2(contentPosition.x, 0f);
        songScrollRect.verticalNormalizedPosition = 1f;

        Canvas.ForceUpdateCanvases();
        songScrollRect.Rebuild(CanvasUpdate.PostLayout);
        lastScrollPosition = songScrollRect.verticalNormalizedPosition;
    }

    private void CollectButtons()
    {
        cards.Clear();
        if (songScrollRect != null && songScrollRect.content != null)
        {
            cards.AddRange(songScrollRect.content.GetComponentsInChildren<Button>(true));
            // Include existing placeholder buttons so all four can be navigated.
            return;
        }

        if (songButtons != null)
            foreach (Button button in songButtons)
                if (button != null && !cards.Contains(button)) cards.Add(button);

        // Keep the original three-button hierarchy working without a Scroll View.
        if (cards.Count > 0) return;
        foreach (string buttonName in DefaultButtonNames)
        {
            Transform child = transform.Find(buttonName);
            Button button = child != null ? child.GetComponent<Button>() : null;
            if (button != null) cards.Add(button);
        }
    }

    private void Update()
    {
        if (!initialized) return;
        if (songScrollRect != null && !scrollContentPrepared)
            FitExistingCardsInViewport();
        ReadPointerHover();

        if (scrollContentOverflows && songScrollRect != null)
        {
            float position = songScrollRect.verticalNormalizedPosition;
            if (Mathf.Abs(position - lastScrollPosition) > 0.001f)
            {
                int index = Mathf.Clamp(Mathf.RoundToInt((1f - position) * (cards.Count - 1)), 0, cards.Count - 1);
                SetSelection(index, false);
                lastScrollPosition = position;
            }
        }

        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.RightArrow)) ChangeSelection(1);
        else if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.LeftArrow)) ChangeSelection(-1);

        float wheel = Input.mouseScrollDelta.y;
        RectTransform scrollViewport = songScrollRect != null
            ? (songScrollRect.viewport != null ? songScrollRect.viewport : songScrollRect.transform as RectTransform)
            : null;
        bool pointerOverScroll = scrollViewport == null ||
            RectTransformUtility.RectangleContainsScreenPoint(scrollViewport, Input.mousePosition);
        if (!scrollContentOverflows && Mathf.Abs(wheel) > 0.01f && pointerOverScroll && Time.unscaledTime >= nextWheelStep)
        {
            ChangeSelection(wheel < 0f ? 1 : -1);
            nextWheelStep = Time.unscaledTime + 0.16f;
        }

        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            LaunchSelectedSong();

        for (int i = 0; i < cards.Count && i < baseScales.Count; i++)
        {
            if (cards[i] == null) continue;
            float multiplier = i == selectedIndex ? selectedScale : unselectedScale;
            Vector3 targetScale = baseScales[i] * (layoutScale * multiplier);
            cards[i].transform.localScale = Vector3.Lerp(cards[i].transform.localScale, targetScale,
                1f - Mathf.Exp(-animationSpeed * Time.unscaledDeltaTime));
        }
    }

    private void ReadPointerHover()
    {
        if (EventSystem.current == null) return;
        Vector2 pointerPosition = Input.mousePosition;
        if (hasPointerPosition && (pointerPosition - lastPointerPosition).sqrMagnitude < 1f) return;
        hasPointerPosition = true;
        lastPointerPosition = pointerPosition;

        var pointer = new PointerEventData(EventSystem.current) { position = pointerPosition };
        raycastResults.Clear();
        EventSystem.current.RaycastAll(pointer, raycastResults);
        foreach (RaycastResult hit in raycastResults)
        {
            Button hitButton = hit.gameObject.GetComponentInParent<Button>();
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] == hitButton) { SetSelection(i); return; }
            }
        }
    }

    private void ChangeSelection(int direction)
    {
        if (cards.Count == 0) return;
        for (int step = 1; step <= cards.Count; step++)
        {
            int candidate = (selectedIndex + direction * step + cards.Count * 2) % cards.Count;
            if (cards[candidate] != null)
            {
                SetSelection(candidate);
                return;
            }
        }
    }

    private void SetSelection(int index, bool keepVisible = true)
    {
        if (index < 0 || index >= cards.Count || cards[index] == null) return;
        selectedIndex = index;
        if (EventSystem.current != null && cards[index].gameObject.activeInHierarchy)
            EventSystem.current.SetSelectedGameObject(cards[index].gameObject);
        if (keepVisible && scrollContentOverflows) EnsureSelectedCardVisible();
    }

    private void FitExistingCardsInViewport()
    {
        if (songScrollRect == null || songScrollRect.content == null || cards.Count == 0) return;

        RectTransform content = songScrollRect.content;
        RectTransform viewport = songScrollRect.viewport != null
            ? songScrollRect.viewport
            : songScrollRect.transform as RectTransform;
        if (viewport == null || content.pivot.y < 0.99f) return;

        Canvas.ForceUpdateCanvases();
        if (viewport.rect.height <= 1f)
        {
            // Keep the scrollable clip within the visible song-list strip.
            float verticalPadding = (1f - viewportHeightFraction) * 0.5f;
            viewport.anchorMin = new Vector2(0f, verticalPadding);
            viewport.anchorMax = new Vector2(1f, 1f - verticalPadding);
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;

            RectTransform scrollbarRect = songScrollRect.verticalScrollbar != null
                ? songScrollRect.verticalScrollbar.transform as RectTransform
                : null;
            if (scrollbarRect != null)
            {
                Vector2 min = scrollbarRect.anchorMin;
                Vector2 max = scrollbarRect.anchorMax;
                min.y = verticalPadding;
                max.y = 1f - verticalPadding;
                scrollbarRect.anchorMin = min;
                scrollbarRect.anchorMax = max;
                Vector2 offsetMin = scrollbarRect.offsetMin;
                Vector2 offsetMax = scrollbarRect.offsetMax;
                offsetMin.y = 0f;
                offsetMax.y = 0f;
                scrollbarRect.offsetMin = offsetMin;
                scrollbarRect.offsetMax = offsetMax;
            }
            Canvas.ForceUpdateCanvases();
        }

        float viewportHeight = viewport.rect.height * viewport.lossyScale.y / content.lossyScale.y;
        if (viewportHeight <= 0f) return;

        // Fit the cards when possible; keep a real scroll area when the list no longer fits.
        songScrollRect.StopMovement();

        float[] rowHeights = new float[cards.Count];
        float totalMaximumHeight = 0f;
        float maximumMultiplier = Mathf.Max(selectedScale, unselectedScale);
        for (int i = 0; i < cards.Count; i++)
        {
            RectTransform rect = cards[i] != null ? cards[i].transform as RectTransform : null;
            if (rect == null) continue;
            rect.localScale = i < baseScales.Count ? baseScales[i] : Vector3.one;
            rowHeights[i] = RectTransformUtility.CalculateRelativeRectTransformBounds(content, rect).size.y;
            totalMaximumHeight += rowHeights[i] * maximumMultiplier;
        }

        const float gap = 8f;
        float gapsHeight = gap * (cards.Count + 1);
        // Enable scrolling whenever the rows exceed the visible list area.
        scrollContentOverflows = totalMaximumHeight + gapsHeight > viewportHeight;
        songScrollRect.vertical = scrollContentOverflows;
        songScrollRect.scrollSensitivity = scrollContentOverflows ? 30f : 0f;
        if (songScrollRect.verticalScrollbar != null)
            songScrollRect.verticalScrollbar.gameObject.SetActive(scrollContentOverflows);

        if (scrollContentOverflows)
        {
            layoutScale = 1f;
            // Add a small safety margin for rotated card art and selection scaling at the last row.
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, totalMaximumHeight + gapsHeight + gap * 2f);
        }
        else
        {
            float availableForCards = Mathf.Max(1f, viewportHeight - gapsHeight);
            layoutScale = totalMaximumHeight > availableForCards
                ? availableForCards / totalMaximumHeight
                : 1f;
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, viewportHeight);
        }
        Canvas.ForceUpdateCanvases();

        float totalSlotHeight = 0f;
        for (int i = 0; i < rowHeights.Length; i++)
            totalSlotHeight += rowHeights[i] * maximumMultiplier * layoutScale;
        float slotGap = scrollContentOverflows
            ? gap
            : Mathf.Max(gap, (viewportHeight - totalSlotHeight) / (cards.Count + 1));
        float cursorFromTop = slotGap;
        float contentHeight = content.rect.height;
        for (int i = 0; i < cards.Count; i++)
        {
            RectTransform rect = cards[i] != null ? cards[i].transform as RectTransform : null;
            if (rect == null) continue;

            float slotHeight = rowHeights[i] * maximumMultiplier * layoutScale;
            Vector2 position = rect.anchoredPosition;
            position.y = contentHeight * 0.5f - cursorFromTop - slotHeight * 0.5f;
            rect.anchoredPosition = position;
            cursorFromTop += slotHeight + slotGap;
        }

        songScrollRect.StopMovement();
        songScrollRect.Rebuild(CanvasUpdate.PostLayout);
        songScrollRect.verticalNormalizedPosition = 1f;
        Canvas.ForceUpdateCanvases();
        songScrollRect.Rebuild(CanvasUpdate.PostLayout);
        lastScrollPosition = songScrollRect.verticalNormalizedPosition;
        scrollContentPrepared = true;
    }

    private void EnsureSelectedCardVisible()
    {
        if (songScrollRect == null || songScrollRect.content == null || selectedIndex < 0 || selectedIndex >= cards.Count)
            return;

        RectTransform viewport = songScrollRect.viewport != null
            ? songScrollRect.viewport
            : songScrollRect.transform as RectTransform;
        RectTransform card = cards[selectedIndex] != null ? cards[selectedIndex].transform as RectTransform : null;
        if (viewport == null || card == null) return;

        Canvas.ForceUpdateCanvases();
        songScrollRect.Rebuild(CanvasUpdate.PostLayout);
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, card);
        float shift = 0f;
        if (bounds.min.y < viewport.rect.min.y)
            shift = viewport.rect.min.y - bounds.min.y;
        else if (bounds.max.y > viewport.rect.max.y)
            shift = viewport.rect.max.y - bounds.max.y;

        if (Mathf.Abs(shift) > 0.1f)
        {
            songScrollRect.content.anchoredPosition += Vector2.up * shift;
            songScrollRect.Rebuild(CanvasUpdate.PostLayout);
        }
        lastScrollPosition = songScrollRect.verticalNormalizedPosition;
    }

    public void LaunchSelectedSong() => LaunchSongAt(selectedIndex);

    private void LaunchSongAt(int index)
    {
        if (mainMenu == null || index < 0 || index >= FallbackSceneNames.Length) return;
        string sceneName = ValueForIndex(sceneNames, FallbackSceneNames, index);
        if (!string.IsNullOrWhiteSpace(sceneName))
        {
            string songName = ValueForIndex(songNames, FallbackSongNames, index);
            string modeName = ValueForIndex(modeNames, FallbackModeNames, index);
            mainMenu.LoadSongScene(sceneName, songName, modeName);
        }
    }

    private static string ValueForIndex(string[] configuredValues, string[] fallbackValues, int index)
    {
        if (configuredValues != null && index < configuredValues.Length)
            return configuredValues[index];
        return index < fallbackValues.Length ? fallbackValues[index] : null;
    }
}
