using System.Collections.Generic;
using UnityEngine;

public enum TutorialHighlightTarget
{
    Banner,
    ForceBar,
    Standings,
    Buttons,
    ThrowButton,
    CenterArea
}

[System.Serializable]
public class ModeTutorialStep
{
    public string title = "Step";
    [TextArea(2, 4)]
    public string message = "Explanation text.";
    public TutorialHighlightTarget highlightTarget = TutorialHighlightTarget.Banner;
}

[System.Serializable]
public class TutorialLayoutSaveData
{
    public HudElementLayout cardBox;
    public HudElementLayout header;
    public HudElementLayout body;
    public HudElementLayout prevBtn;
    public HudElementLayout nextBtn;
    public HudElementLayout closeBtn;

    public string prevBtnText;
    public string nextBtnText;
    public string doneBtnText;
    public string closeBtnText;
}

public class JolenTutorialSystem : MonoBehaviour
{
    [Header("Tutorial Behavior & Button Labels")]
    public bool showTutorialOnFirstModeStart = true;
    public bool showLastStepAfterPamano = true;
    public string tutorialButtonText = "Tutorial";
    public string prevButtonText = "Prev";
    public string nextButtonText = "Next";
    public string doneButtonText = "Done";
    public string closeButtonText = "Close";

    [Header("Tutorial Card Visuals")]
    [Tooltip("Custom background image for the tutorial popup card (leave empty for default dark panel)")]
    public Texture2D cardBackground;
    [Tooltip("Pixels kept un-stretched at the edges of Card Background (9-slice). 0 = plain stretch")]
    [Range(0, 64)] public int cardBorder = 12;
    public Color titleColor = new Color(1f, 0.88f, 0.25f, 1f);
    public Color bodyColor = Color.white;

    [Header("Mode 1 & Mode 2 Tutorial Steps")]
    public List<ModeTutorialStep> mode1Steps = new List<ModeTutorialStep>
    {
        new ModeTutorialStep
        {
            title = "1. Mano Toss & Aiming",
            message = "Toss your Pamato toward the Mano line first. Nearest player shoots first in Bilog.",
            highlightTarget = TutorialHighlightTarget.Banner
        },
        new ModeTutorialStep
        {
            title = "2. Power & Aim Controls",
            message = "Drag with Left Mouse or hold SPACE to charge force, then release to shoot Taya marbles outside the Bilog circle.",
            highlightTarget = TutorialHighlightTarget.ForceBar
        },
        new ModeTutorialStep
        {
            title = "3. Captures vs. Kulong",
            message = "Knocking Taya outside the circle scores captures and bonus turns. Stopping inside the circle (Kulong) ends your turn.",
            highlightTarget = TutorialHighlightTarget.Standings
        }
    };

    public List<ModeTutorialStep> mode2Steps = new List<ModeTutorialStep>
    {
        new ModeTutorialStep
        {
            title = "1. Target Hole Sequence",
            message = "Sink your Pamato into the highlighted hole in sequence (Hole 1 -> Hole 2 -> Hole 3 -> Hole 2 -> Hole 1).",
            highlightTarget = TutorialHighlightTarget.CenterArea
        },
        new ModeTutorialStep
        {
            title = "2. Flick, Toss & Target Switching",
            message = "Use T to toggle Pitik flick and Tudla toss, Y on first hole for the yellow line, and TAB to switch targets.",
            highlightTarget = TutorialHighlightTarget.ThrowButton
        },
        new ModeTutorialStep
        {
            title = "3. Standings, Hits & Winning",
            message = "Track each player's target hole and Taya stakes in Standings. Hitting opponent marbles can send them back or skip a hole.",
            highlightTarget = TutorialHighlightTarget.Standings
        }
    };

    [Header("Tutorial Popup — Layout (Press F2 while tutorial is open to edit live!)")]
    public HudElementLayout cardLayout = new HudElementLayout(HudAnchor.TopLeft, Vector2.zero, new Vector2(440f, 200f), 15);
    public HudElementLayout headerLayout = new HudElementLayout(HudAnchor.TopLeft, Vector2.zero, Vector2.zero, 16, TextAnchor.UpperLeft);
    public HudElementLayout bodyLayout = new HudElementLayout(HudAnchor.TopLeft, Vector2.zero, Vector2.zero, 14, TextAnchor.UpperLeft);
    public HudElementLayout prevBtnLayout = new HudElementLayout(HudAnchor.TopLeft, Vector2.zero, new Vector2(85f, 30f), 14);
    public HudElementLayout nextBtnLayout = new HudElementLayout(HudAnchor.TopLeft, Vector2.zero, new Vector2(105f, 30f), 14);
    public HudElementLayout closeBtnLayout = new HudElementLayout(HudAnchor.TopLeft, Vector2.zero, new Vector2(85f, 30f), 14);

    private bool isOpen = false;
    private int stepIndex = 0;

    public bool IsOpen => isOpen;

    public void OnModeStarted(JolenCourtGenerator.GameMode mode)
    {
        if (showTutorialOnFirstModeStart)
        {
            ShowStepForMode(mode, 0);
        }
    }

    public void OnPamanoFinished(JolenCourtGenerator.GameMode mode)
    {
        if (!showLastStepAfterPamano) return;

        var steps = GetStepsForMode(mode);
        if (steps == null || steps.Count == 0) return;

        ShowStepForMode(mode, steps.Count - 1);
    }

    public void ShowStepForMode(JolenCourtGenerator.GameMode mode, int index)
    {
        var steps = GetStepsForMode(mode);
        if (steps == null || steps.Count == 0) return;

        stepIndex = Mathf.Clamp(index, 0, steps.Count - 1);
        isOpen = true;
    }

    public void OpenForMode(JolenCourtGenerator.GameMode mode)
    {
        ShowStepForMode(mode, 0);
    }

    public void Close()
    {
        isOpen = false;
    }

    public List<ModeTutorialStep> GetStepsForMode(JolenCourtGenerator.GameMode mode)
    {
        return mode == JolenCourtGenerator.GameMode.Mode2_TatlongButas ? mode2Steps : mode1Steps;
    }

    public TutorialLayoutSaveData CaptureSaveData()
    {
        return new TutorialLayoutSaveData
        {
            cardBox = cardLayout,
            header = headerLayout,
            body = bodyLayout,
            prevBtn = prevBtnLayout,
            nextBtn = nextBtnLayout,
            closeBtn = closeBtnLayout,
            prevBtnText = prevButtonText,
            nextBtnText = nextButtonText,
            doneBtnText = doneButtonText,
            closeBtnText = closeButtonText
        };
    }

    public void ApplySaveData(TutorialLayoutSaveData data)
    {
        if (data == null) return;
        cardLayout.CopyFrom(data.cardBox);
        headerLayout.CopyFrom(data.header);
        bodyLayout.CopyFrom(data.body);
        prevBtnLayout.CopyFrom(data.prevBtn);
        nextBtnLayout.CopyFrom(data.nextBtn);
        closeBtnLayout.CopyFrom(data.closeBtn);

        if (!string.IsNullOrEmpty(data.prevBtnText)) prevButtonText = data.prevBtnText;
        if (!string.IsNullOrEmpty(data.nextBtnText)) nextButtonText = data.nextBtnText;
        if (!string.IsNullOrEmpty(data.doneBtnText)) doneButtonText = data.doneBtnText;
        if (!string.IsNullOrEmpty(data.closeBtnText)) closeButtonText = data.closeBtnText;
    }

    public void DrawOverlay(
        MarbleGameManager owner,
        JolenCourtGenerator.GameMode currentMode,
        Rect bannerRect,
        Rect standingsRect,
        Rect forceRect,
        Rect buttonsRect,
        Rect throwButtonRect)
    {
        if (!isOpen) return;

        var steps = GetStepsForMode(currentMode);
        if (steps == null || steps.Count == 0)
        {
            isOpen = false;
            return;
        }

        stepIndex = Mathf.Clamp(stepIndex, 0, steps.Count - 1);
        ModeTutorialStep step = steps[stepIndex];
        Rect spot = GetSpotlightRect(owner, currentMode, step.highlightTarget, bannerRect, standingsRect, forceRect, buttonsRect, throwButtonRect);
        DrawSpotlightMask(spot);

        float defaultW = cardLayout.size.x > 0f ? cardLayout.size.x : 440f;
        float defaultH = cardLayout.size.y > 0f ? cardLayout.size.y : 200f;
        float defaultX = Mathf.Clamp(spot.center.x - defaultW * 0.5f, 20f, Screen.width - defaultW - 20f);
        float defaultY = spot.yMax + 18f > Screen.height - defaultH - 20f
            ? Mathf.Max(20f, spot.y - defaultH - 18f)
            : spot.yMax + 18f;

        Rect card = owner.GetAdjustedRect(new Rect(defaultX, defaultY, defaultW, defaultH), cardLayout);
        Rect headRect = owner.GetAdjustedRect(new Rect(card.x + 16f, card.y + 12f, card.width - 32f, 44f), headerLayout);
        Rect bodyRect = owner.GetAdjustedRect(new Rect(card.x + 16f, card.y + 58f, card.width - 32f, Mathf.Max(40f, card.height - 108f)), bodyLayout);

        float btnY = card.yMax - 42f;
        Rect prevRect = owner.GetAdjustedRect(new Rect(card.x + 16f, btnY, 85f, 30f), prevBtnLayout);
        Rect nextRect = owner.GetAdjustedRect(new Rect(card.x + 110f, btnY, 105f, 30f), nextBtnLayout);
        Rect closeRect = owner.GetAdjustedRect(new Rect(card.xMax - 101f, btnY, 85f, 30f), closeBtnLayout);

        if (owner.IsHudEditMode)
        {
            var items = new List<KeyValuePair<HudElementLayout, Rect>>
            {
                new KeyValuePair<HudElementLayout, Rect>(cardLayout, card),
                new KeyValuePair<HudElementLayout, Rect>(headerLayout, headRect),
                new KeyValuePair<HudElementLayout, Rect>(bodyLayout, bodyRect),
                new KeyValuePair<HudElementLayout, Rect>(prevBtnLayout, prevRect),
                new KeyValuePair<HudElementLayout, Rect>(nextBtnLayout, nextRect),
                new KeyValuePair<HudElementLayout, Rect>(closeBtnLayout, closeRect)
            };
            owner.HandleGenericEditInput(items);
        }

        // Card Background
        Matrix4x4 mCard = owner.BeginHudRotation(card, cardLayout.rotation);
        Color prevColor = GUI.color;
        if (cardBackground != null)
        {
            GUIStyle cardBgStyle = owner.MakeHudBoxStyle(cardBackground, cardLayout.fontSize, TextAnchor.UpperLeft);
            cardBgStyle.border = new RectOffset(cardBorder, cardBorder, cardBorder, cardBorder);
            GUI.Box(card, GUIContent.none, cardBgStyle);
        }
        else
        {
            GUI.color = new Color(0.12f, 0.13f, 0.16f, 0.96f);
            GUI.DrawTexture(card, Texture2D.whiteTexture);
            GUI.color = new Color(1f, 0.85f, 0.15f, 1f);
            GUI.DrawTexture(new Rect(card.x, card.y, card.width, 3f), Texture2D.whiteTexture);
            GUI.color = prevColor;
        }
        owner.EndHudRotation(mCard);

        // Header Text
        Matrix4x4 mHead = owner.BeginHudRotation(headRect, headerLayout.rotation);
        GUIStyle headStyle = owner.CreateStaticLabelStyle(headerLayout.fontSize, owner.titleFont, titleColor, headerLayout.textAlign, FontStyle.Bold, true);
        string modeTag = currentMode == JolenCourtGenerator.GameMode.Mode2_TatlongButas
            ? "MODE 2 TUTORIAL"
            : "MODE 1 TUTORIAL";
        string headerText = $"{modeTag} ({stepIndex + 1}/{steps.Count}) — {step.title}";
        owner.DrawHudLabel(owner.PadRect(headRect, headerLayout), headerText, headStyle);
        owner.EndHudRotation(mHead);

        // Body Text
        Matrix4x4 mBody = owner.BeginHudRotation(bodyRect, bodyLayout.rotation);
        GUIStyle bodyStyle = owner.CreateStaticLabelStyle(bodyLayout.fontSize, owner.bodyFont, bodyColor, bodyLayout.textAlign, FontStyle.Normal, true);
        owner.DrawHudLabel(owner.PadRect(bodyRect, bodyLayout), step.message, bodyStyle);
        owner.EndHudRotation(mBody);

        // Prev / Next / Close Buttons
        Color btnFallback = new Color(0.24f, 0.26f, 0.30f, 0.96f);

        Matrix4x4 mPrev = owner.BeginHudRotation(prevRect, prevBtnLayout.rotation);
        if (owner.DrawHoverImageButton(prevRect, prevButtonText,
            owner.setupButtonImage, owner.setupButtonSelectedImage, prevBtnLayout.fontSize, owner.buttonTextColor, btnFallback,
            false, null, prevBtnLayout.textAlign) && !owner.IsHudEditMode && stepIndex > 0)
        {
            stepIndex--;
        }
        owner.EndHudRotation(mPrev);

        bool isLast = stepIndex >= steps.Count - 1;
        string nextLabel = isLast ? doneButtonText : nextButtonText;
        Matrix4x4 mNext = owner.BeginHudRotation(nextRect, nextBtnLayout.rotation);
        if (owner.DrawHoverImageButton(nextRect, nextLabel,
            owner.mode1ButtonImage, owner.mode1ButtonHoverImage, nextBtnLayout.fontSize, owner.buttonTextColor, new Color(0.18f, 0.65f, 0.32f, 1f),
            false, null, nextBtnLayout.textAlign) && !owner.IsHudEditMode)
        {
            owner.EndHudRotation(mNext);
            if (isLast) Close();
            else stepIndex++;
            return;
        }
        owner.EndHudRotation(mNext);

        Matrix4x4 mClose = owner.BeginHudRotation(closeRect, closeBtnLayout.rotation);
        if (owner.DrawHoverImageButton(closeRect, closeButtonText,
            owner.mode2ButtonImage, owner.mode2ButtonHoverImage, closeBtnLayout.fontSize, owner.buttonTextColor, new Color(0.75f, 0.20f, 0.20f, 1f),
            false, null, closeBtnLayout.textAlign) && !owner.IsHudEditMode)
        {
            owner.EndHudRotation(mClose);
            Close();
            return;
        }
        owner.EndHudRotation(mClose);

        if (owner.IsHudEditMode)
        {
            Color c = new Color(1f, 0.85f, 0.1f, 0.95f);
            Color sel = new Color(0.2f, 1f, 0.4f, 1f);
            owner.DrawHudOutline(card, "TUTORIAL CARD", owner.HudSelectedId == 0 ? sel : c);
            owner.DrawHudOutline(headRect, "TUTORIAL HEADER", owner.HudSelectedId == 1 ? sel : c);
            owner.DrawHudOutline(bodyRect, "TUTORIAL BODY", owner.HudSelectedId == 2 ? sel : c);
            owner.DrawHudOutline(prevRect, "PREV BTN", owner.HudSelectedId == 3 ? sel : c);
            owner.DrawHudOutline(nextRect, "NEXT BTN", owner.HudSelectedId == 4 ? sel : c);
            owner.DrawHudOutline(closeRect, "CLOSE BTN", owner.HudSelectedId == 5 ? sel : c);

            owner.DrawUniversalEditPanel(
                new string[] { "TUTORIAL CARD", "TUTORIAL HEADER", "TUTORIAL BODY", "PREV BTN", "NEXT BTN", "CLOSE BTN" },
                new HudElementLayout[] { cardLayout, headerLayout, bodyLayout, prevBtnLayout, nextBtnLayout, closeBtnLayout },
                4);
            owner.DrawEditBottomBar();
        }
    }

    public void DrawEditFields(MarbleGameManager owner, JolenCourtGenerator.GameMode currentMode, int idx, ref float y, Rect p)
    {
        var steps = GetStepsForMode(currentMode);
        ModeTutorialStep curStep = (steps != null && steps.Count > 0)
            ? steps[Mathf.Clamp(stepIndex, 0, steps.Count - 1)]
            : null;

        switch (idx)
        {
            case 1:
                if (curStep != null) owner.HudTextField("Step Title", ref curStep.title, false, ref y, p);
                break;
            case 2:
                if (curStep != null) owner.HudTextField("Step Message", ref curStep.message, true, ref y, p);
                break;
            case 3:
                owner.HudTextField("Prev Button", ref prevButtonText, false, ref y, p);
                break;
            case 4:
                owner.HudTextField("Next Button", ref nextButtonText, false, ref y, p);
                owner.HudTextField("Done Button (last step)", ref doneButtonText, false, ref y, p);
                break;
            case 5:
                owner.HudTextField("Close Button", ref closeButtonText, false, ref y, p);
                break;
        }
    }

    private Rect ProjectWorldCircleToScreenRect(Camera cam, Vector3 worldCenter, float worldRadius)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null)
        {
            return new Rect(Screen.width * 0.5f - 110f, Screen.height * 0.5f - 110f, 220f, 220f);
        }

        Vector3 spCenter = cam.WorldToScreenPoint(worldCenter);
        if (spCenter.z <= 0.05f)
        {
            return new Rect(-500f, -500f, 10f, 10f);
        }

        Vector3 rightEdge = worldCenter + cam.transform.right * Mathf.Max(0.15f, worldRadius);
        Vector3 spRight = cam.WorldToScreenPoint(rightEdge);
        float screenRadius = Mathf.Clamp(Mathf.Abs(spRight.x - spCenter.x), 36f, 220f);

        float guiCenterX = spCenter.x;
        float guiCenterY = Screen.height - spCenter.y;
        float boxSize = screenRadius * 2.2f;

        return new Rect(guiCenterX - boxSize * 0.5f, guiCenterY - boxSize * 0.5f, boxSize, boxSize);
    }

    private Rect GetSpotlightRect(
        MarbleGameManager owner,
        JolenCourtGenerator.GameMode currentMode,
        TutorialHighlightTarget target,
        Rect bannerRect,
        Rect standingsRect,
        Rect forceRect,
        Rect buttonsRect,
        Rect throwButtonRect)
    {
        switch (target)
        {
            case TutorialHighlightTarget.ThrowButton:
                if (throwButtonRect.width > 4f && throwButtonRect.height > 4f)
                {
                    return new Rect(throwButtonRect.x - 6f, throwButtonRect.y - 6f, throwButtonRect.width + 12f, throwButtonRect.height + 12f);
                }
                return new Rect(buttonsRect.x - 6f, buttonsRect.y - 6f, buttonsRect.width + 12f, buttonsRect.height + 12f);

            case TutorialHighlightTarget.ForceBar:
                return new Rect(forceRect.x - 6f, forceRect.y - 6f, forceRect.width + 12f, forceRect.height + 30f);

            case TutorialHighlightTarget.Standings:
                return new Rect(standingsRect.x - 6f, standingsRect.y - 6f, standingsRect.width + 12f, standingsRect.height + 12f);

            case TutorialHighlightTarget.Buttons:
                return new Rect(buttonsRect.x - 6f, buttonsRect.y - 6f, buttonsRect.width + 12f, buttonsRect.height + 12f);

            case TutorialHighlightTarget.CenterArea:
                if (owner != null && owner.court != null)
                {
                    Camera cam = owner.mainCamera != null ? owner.mainCamera : Camera.main;
                    if (currentMode == JolenCourtGenerator.GameMode.Mode2_TatlongButas)
                    {
                        int holeIdx = owner.GetActiveTutorialTargetHoleIndex();
                        Vector3 holeWorld = owner.court.GetTatlongHoleWorldPosition(holeIdx);
                        float holeWorldR = owner.court.tatlongHoleRadius * owner.court.transform.lossyScale.x * 1.4f;
                        return ProjectWorldCircleToScreenRect(cam, holeWorld, holeWorldR);
                    }
                    else
                    {
                        Vector3 bilogWorld = owner.court.transform.TransformPoint(
                            new Vector3(owner.court.bilogCenter.x, 0.03f, owner.court.bilogCenter.y));
                        float bilogWorldR = owner.court.bilogRadius * owner.court.transform.lossyScale.x;
                        return ProjectWorldCircleToScreenRect(cam, bilogWorld, bilogWorldR);
                    }
                }
                return new Rect(Screen.width * 0.5f - 110f, Screen.height * 0.5f - 110f, 220f, 220f);

            default:
                return new Rect(bannerRect.x - 6f, bannerRect.y - 6f, bannerRect.width + 12f, bannerRect.height + 12f);
        }
    }

    private void DrawSpotlightMask(Rect hole)
    {
        Rect clamped = new Rect(
            Mathf.Clamp(hole.x, 0f, Screen.width),
            Mathf.Clamp(hole.y, 0f, Screen.height),
            Mathf.Clamp(hole.width, 0f, Screen.width),
            Mathf.Clamp(hole.height, 0f, Screen.height)
        );
        clamped.width = Mathf.Min(clamped.width, Screen.width - clamped.x);
        clamped.height = Mathf.Min(clamped.height, Screen.height - clamped.y);

        Color prev = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.72f);

        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, clamped.y), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0f, clamped.yMax, Screen.width, Mathf.Max(0f, Screen.height - clamped.yMax)), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0f, clamped.y, clamped.x, clamped.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(clamped.xMax, clamped.y, Mathf.Max(0f, Screen.width - clamped.xMax), clamped.height), Texture2D.whiteTexture);

        if (clamped.width > 4f && clamped.height > 4f)
        {
            GUI.color = new Color(1f, 0.85f, 0.15f, 1f);
            GUI.DrawTexture(new Rect(clamped.x - 2f, clamped.y - 2f, clamped.width + 4f, 3f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(clamped.x - 2f, clamped.yMax - 1f, clamped.width + 4f, 3f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(clamped.x - 2f, clamped.y, 3f, clamped.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(clamped.xMax - 1f, clamped.y, 3f, clamped.height), Texture2D.whiteTexture);
        }

        GUI.color = prev;
    }
}