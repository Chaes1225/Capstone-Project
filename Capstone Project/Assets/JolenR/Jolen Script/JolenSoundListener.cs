using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class ButtonSoundListener : MonoBehaviour
{
    private void Update()
    {
        // Hinahanap at binibigyan ng sound ang bawat button, kasama na ang mga bagong litaw na buttons
        Button[] allButtons = Object.FindObjectsByType<Button>(FindObjectsSortMode.None);

        foreach (Button btn in allButtons)
        {
            // Tinitiyak na hindi madoble ang pag-add ng listener
            // Gumagamit tayo ng tag o kaya ay tinitingnan natin kung na-setup na
            if (btn.gameObject.GetComponent<ClickSoundHook>() == null)
            {
                btn.gameObject.AddComponent<ClickSoundHook>();
            }
        }
    }
}

// Helper script para sa bawat indibidwal na button
public class ClickSoundHook : MonoBehaviour, IPointerClickHandler
{
    public void OnPointerClick(PointerEventData eventData)
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayButtonClickSound();
        }
    }
}