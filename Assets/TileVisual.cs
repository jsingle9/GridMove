using UnityEngine;

public class TileVisual : MonoBehaviour
{
    SpriteRenderer sr;
    Color baseColor;
    public bool isHighlighted;

    [SerializeField] private string sortingLayerName = "Highlight";
    [SerializeField] private int baseSortingOrder = 0;
    [SerializeField] private int highlightSortingOrder = 4;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.sortingLayerName = sortingLayerName;
            sr.sortingOrder = baseSortingOrder;
        }
    }

    public void SetBaseColor(Color color)
    {
        baseColor = color;
        if(!isHighlighted)
          sr.color = color;
    }

    public void Highlight()
    {
        Debug.Log($"[TileVisual.Highlight] Called on {gameObject.name}");
        isHighlighted = true;

        if (sr == null)
        {
            Debug.LogError($"[TileVisual.Highlight] SpriteRenderer is null on {gameObject.name}!");
            return;
        }

        Debug.Log($"[TileVisual.Highlight] Before: sr.color = {sr.color}");
        sr.color = new Color(1f, 1f, 0f, 1f); // Yellow, full opacity
        Debug.Log($"[TileVisual.Highlight] After: sr.color = {sr.color}");
    }

    public void ClearHighlight()
    {
        isHighlighted = false;
        sr.color = baseColor;
    }
}
