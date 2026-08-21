using UnityEngine;
using TMPro;

public class GameManager : MonoBehaviour
{
    [Header("Game Settings")]
    public int totalLata = 3; // Ginawa nating 3 dahil 3 lata muna ang setup mo
    public int tumumbangLata = 0;

    [Header("UI Elements")]
    public TextMeshProUGUI statusText;

    void Start()
    {
        // Sinisiguro na walang nakasulat sa text sa simula ng laro
        if (statusText != null) statusText.text = "";
    }

    public void LataTumumba()
    {
        tumumbangLata++;

        // Kapag natumba na ang lahat ng 3 lata
        if (tumumbangLata >= totalLata)
        {
            if (statusText != null) statusText.text = "SUCCESS! Round Clear!";
        }
    }

    public void CheckGameOver()
    {
        // Kapag naubos ang tsinelas pero may nakatayo pang lata
        if (tumumbangLata < totalLata)
        {
            if (statusText != null) statusText.text = "GAME OVER! Retry Round";
        }
    }
}