using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class Dot : MonoBehaviour
{
    public Unit currentUnit;
    public Material hoverMaterial;

    private Collider dotCollider;
    private MeshRenderer meshRenderer;
    private Material defaultMaterial;
    private Color baseColor;
    private bool isRangeHighlighted;

    // Список 4-х плиток, перекрываемых этим Дотом
    private List<Plate> occupiedPlates = new List<Plate>();

    private void Awake()
    {
        dotCollider = GetComponent<Collider>();
        meshRenderer = GetComponent<MeshRenderer>();
        if (meshRenderer != null)
        {
            defaultMaterial = meshRenderer.material;
            baseColor = defaultMaterial.color;
        }
    }

    public void CacheAdjacentPlates()
    {
        if (occupiedPlates.Count == 4) return;

        Plate[] allPlates = FindObjectsOfType<Plate>();

        occupiedPlates = allPlates
            .OrderBy(p => Vector3.Distance(transform.position, p.transform.position))
            .Take(4)
            .ToList();
    }

    public void SetUnit(Unit newUnit)
    {
        CacheAdjacentPlates();

        if (currentUnit != null && newUnit != currentUnit)
        {
            ClearUnit();
        }

        currentUnit = newUnit;

        if (currentUnit != null)
        {
            foreach (var plate in occupiedPlates)
            {
                if (plate != null)
                {
                    plate.currentUnit = currentUnit;
                }
            }
        }
    }

    public void ClearUnit()
    {
        CacheAdjacentPlates();

        if (currentUnit != null)
        {
            foreach (var plate in occupiedPlates)
            {
                if (plate != null && plate.currentUnit == currentUnit)
                {
                    plate.currentUnit = null;
                    plate.ClearRangeHighlight();
                }
            }
        }
        currentUnit = null;
        ClearRangeHighlight();
    }

    private void OnMouseDown()
    {
        if (Unit.SelectedUnit != null && Unit.SelectedUnit.unitData != null && Unit.SelectedUnit.unitData.unitSize == 2)
        {
            Unit.SelectedUnit.MoveToDot(this);
        }
    }

    private void OnMouseEnter()
    {
        if (dotCollider != null && !dotCollider.enabled) return;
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
            SetActiveState(dotCollider != null && dotCollider.enabled);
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
            SetActiveState(dotCollider != null && dotCollider.enabled);
        }
    }

    public void SetActiveState(bool active)
    {
        if (dotCollider != null) dotCollider.enabled = active;

        if (meshRenderer != null && meshRenderer.material != null)
        {
            Color c = meshRenderer.material.color;
            float targetAlpha = active ? (145f / 255f) : (38f / 255f);
            meshRenderer.material.color = new Color(c.r, c.g, c.b, targetAlpha);
        }
    }
}