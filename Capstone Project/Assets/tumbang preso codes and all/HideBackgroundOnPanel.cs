using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class HideBackgroundOnPanel : MonoBehaviour
{
    [Header("I-drag lang dito ang mga Panel na gusto mong solo sa screen")]
    public GameObject[] panels;

    private Dictionary<GameObject, bool> savedStates = new Dictionary<GameObject, bool>();
    private bool isHidden = false;

    void LateUpdate()
    {
        GameObject activePanel = GetActivePanel();

        if (activePanel != null)
        {
            if (!isHidden)
            {
                savedStates.Clear();
                Canvas rootCanvas = activePanel.GetComponentInParent<Canvas>();
                if (rootCanvas != null)
                {
                    CollectAndHideSiblings(rootCanvas.rootCanvas.transform, activePanel.transform);
                }
                isHidden = true;
            }
            else
            {
                foreach (var item in savedStates)
                {
                    if (item.Key != null && item.Key.activeSelf && !IsProtected(item.Key.transform, activePanel.transform))
                        item.Key.SetActive(false);
                }
            }
        }
        else if (isHidden)
        {
            foreach (var item in savedStates)
            {
                if (item.Key != null)
                    item.Key.SetActive(item.Value);
            }
            savedStates.Clear();
            isHidden = false;
        }
    }

    GameObject GetActivePanel()
    {
        if (panels == null) return null;
        for (int i = 0; i < panels.Length; i++)
        {
            if (panels[i] != null && panels[i].activeInHierarchy)
                return panels[i];
        }
        return null;
    }

    bool IsProtected(Transform t, Transform activeTarget)
    {
        if (t == activeTarget || activeTarget.IsChildOf(t)) return true;

        if (panels != null)
        {
            for (int i = 0; i < panels.Length; i++)
            {
                if (panels[i] != null && (t == panels[i].transform || panels[i].transform.IsChildOf(t)))
                    return true;
            }
        }
        return false;
    }

    void CollectAndHideSiblings(Transform parent, Transform targetPanel)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);

            if (child.GetComponent<EventSystem>() != null) continue;
            if (child == targetPanel) continue;

            if (targetPanel.IsChildOf(child))
            {
                CollectAndHideSiblings(child, targetPanel);
            }
            else if (!IsProtected(child, targetPanel))
            {
                GameObject go = child.gameObject;
                if (!savedStates.ContainsKey(go))
                    savedStates[go] = go.activeSelf;

                go.SetActive(false);
            }
        }
    }
}