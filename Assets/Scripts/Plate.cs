using UnityEngine;

public class Plate : MonoBehaviour
{
    public Unit currentUnit;
    public Material hoverMaterial; // Перетащите сюда материал подсветки в Инспекторе

    private Collider plateCollider;
    private MeshRenderer meshRenderer;
    private Material defaultMaterial;
    private Color baseColor;
    private bool isRangeHighlighted;

    private void Awake()
    {
        plateCollider = GetComponent<Collider>();
        meshRenderer = GetComponent<MeshRenderer>();
        if (meshRenderer != null)
        {
            defaultMaterial = meshRenderer.material;
            baseColor = defaultMaterial.color;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        Unit enteringUnit = other.GetComponentInParent<Unit>();
        if (enteringUnit != null)
        {
            currentUnit = enteringUnit;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        Unit exitingUnit = other.GetComponentInParent<Unit>();
        if (exitingUnit != null && currentUnit == exitingUnit)
        {
            currentUnit = null;
            ClearRangeHighlight();
        }
    }

    private void OnMouseDown()
    {
        if (Unit.SelectedUnit != null && Unit.SelectedUnit.unitData != null && Unit.SelectedUnit.unitData.unitSize == 1)
        {
            Unit.SelectedUnit.MoveToPlate(this);
        }
    }

    private void OnMouseEnter()
    {
        if (plateCollider != null && !plateCollider.enabled) return;
        if (hoverMaterial != null && meshRenderer != null)
        {
            meshRenderer.material = hoverMaterial;
        }
    }

    private void OnMouseExit()
    {
        if (defaultMaterial != null && meshRenderer != null)
        {
            meshRenderer.material = defaultMaterial;
            if (isRangeHighlighted)
            {
                meshRenderer.material.color = baseColor;
            }
            SetActiveState(plateCollider != null && plateCollider.enabled);
        }
    }

    public void SetRangeHighlightColor(Color color)
    {
        if (meshRenderer == null || meshRenderer.material == null) return;
        isRangeHighlighted = true;
        Color c = color;
        c.a = meshRenderer.material.color.a;
        meshRenderer.material.color = c;
    }

    public void ClearRangeHighlight()
    {
        isRangeHighlighted = false;
        if (meshRenderer != null && defaultMaterial != null)
        {
            meshRenderer.material = defaultMaterial;
            meshRenderer.material.color = baseColor;
            SetActiveState(plateCollider != null && plateCollider.enabled);
        }
    }

    public void SetActiveState(bool active)
    {
        if (plateCollider != null) plateCollider.enabled = active;

        if (meshRenderer != null && meshRenderer.material != null)
        {
            Color c = meshRenderer.material.color;
            float targetAlpha = active ? (145f / 255f) : (38f / 255f);
            meshRenderer.material.color = new Color(c.r, c.g, c.b, targetAlpha);
        }
    }
}