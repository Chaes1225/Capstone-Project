using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[AddComponentMenu("UI/Effects/UI Gradient")]
public class UIGradient : BaseMeshEffect
{
    [Header("Horizontal Colors")]
    [Tooltip("Left side color (Alpha 255 = fully opaque)")]
    public Color leftColor = new Color(0f, 0f, 0f, 1f);

    [Tooltip("Right side color (Alpha 0 = completely transparent)")]
    public Color rightColor = new Color(0f, 0f, 0f, 0f);

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;

        List<UIVertex> vertices = new List<UIVertex>();
        vh.GetUIVertexStream(vertices);

        if (vertices.Count == 0) return;

        // Find the horizontal boundaries (left-most and right-most X coordinates)
        float leftX = vertices[0].position.x;
        float rightX = vertices[0].position.x;

        for (int i = 1; i < vertices.Count; i++)
        {
            float x = vertices[i].position.x;
            if (x > rightX) rightX = x;
            else if (x < leftX) leftX = x;
        }

        float width = rightX - leftX;
        if (Mathf.Approximately(width, 0f)) return;

        // Interpolate vertex colors horizontally
        for (int i = 0; i < vertices.Count; i++)
        {
            UIVertex vertex = vertices[i];
            float t = Mathf.Clamp01((vertex.position.x - leftX) / width);
            vertex.color = Color.Lerp(leftColor, rightColor, t);
            vertices[i] = vertex;
        }

        vh.Clear();
        vh.AddUIVertexTriangleStream(vertices);
    }
}