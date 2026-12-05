using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Unit : MonoBehaviour
{
    [Header("Данные и ссылки")]
    public Animator animator;
    public UnitData unitData;
    public float moveSpeed = 5f;
    public Plate currentPlate;
    public Dot currentDot; // Ссылка на текущую точку для толстяка (unitSize == 2)
    public Transform attackRange;
    public Transform movementRange;
    public bool isMoving;

    [Header("Подсветка радиуса движения")]
    public Color moveRangeBlinkColor = new Color(0.2f, 1f, 0.35f, 1f);
    public float blinkSpeed = 2f;

    public static Unit SelectedUnit { get; private set; }

    private SpriteRenderer spriteRenderer;
    private Coroutine blinkCoroutine;
    private Coroutine rangeHighlightCoroutine;
    private List<Plate> highlightedPlates = new List<Plate>();
    private List<Dot> highlightedDots = new List<Dot>();

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
    }

    private void Start()
    {
        if (unitData != null && unitData.unitSize == 2 && currentDot != null)
        {
            currentDot.SetUnit(this);
            transform.position = GetFlatPosition(currentDot.transform.position);
        }
        else if (currentPlate != null)
        {
            currentPlate.currentUnit = this;
            transform.position = GetFlatPosition(currentPlate.transform.position);
        }
    }

    private void OnMouseDown()
    {
        if (isMoving || (TurnManager.Instance && TurnManager.Instance.CurrentUnit != this)) return;

        if (SelectedUnit == this) Deselect();
        else SelectUnit();
    }

    public void SelectUnit()
    {
        SelectedUnit?.Deselect();
        SelectedUnit = this;

        if (PlateManager.Instance && unitData) PlateManager.Instance.SwitchGridMode(unitData.unitSize);

        if (blinkCoroutine != null) StopCoroutine(blinkCoroutine);
        blinkCoroutine = StartCoroutine(BlinkRoutine());

        StartMovementRangeHighlight();
    }

    public void MoveToPlate(Plate targetPlate)
    {
        if (isMoving || targetPlate == null || (targetPlate.currentUnit != null && targetPlate.currentUnit != this)) return;
        if (!IsInRange(targetPlate.transform.position)) return;

        Deselect();
        StartCoroutine(MoveRoutine(targetPlate.transform.position, () => {
            if (currentPlate != null) currentPlate.currentUnit = null;
            currentPlate = targetPlate;
            currentPlate.currentUnit = this;
        }));
    }

    public void MoveToDot(Dot targetDot)
    {
        if (isMoving || targetDot == null || (targetDot.currentUnit != null && targetDot.currentUnit != this)) return;
        if (!IsInRange(targetDot.transform.position)) return;

        Deselect();
        StartCoroutine(MoveRoutine(targetDot.transform.position, () => {
            if (currentDot != null)
            {
                currentDot.ClearUnit();
            }

            currentDot = targetDot;
            currentDot.SetUnit(this);
        }));
    }

    private bool IsInRange(Vector3 targetPos)
    {
        if (movementRange == null) return true;
        Collider col = movementRange.GetComponent<Collider>();
        if (col == null) return true;
        return col.bounds.Contains(new Vector3(targetPos.x, col.bounds.center.y, targetPos.z));
    }

    private IEnumerator MoveRoutine(Vector3 targetPos, System.Action onComplete)
    {
        isMoving = true;
        Vector3 destination = GetFlatPosition(targetPos);

        if (spriteRenderer != null && destination.x != transform.position.x)
        {
            spriteRenderer.flipX = destination.x > transform.position.x;
        }

        if (animator != null) animator.SetTrigger("move");

        while (Vector3.Distance(transform.position, destination) > 0.05f)
        {
            transform.position = Vector3.MoveTowards(transform.position, destination, moveSpeed * Time.deltaTime);
            yield return null;
        }

        transform.position = destination;

        if (spriteRenderer != null) spriteRenderer.flipX = false;

        if (animator != null)
        {
            animator.ResetTrigger("move");
            animator.Play("IDLE", 0, 0f);
        }

        onComplete?.Invoke();

        isMoving = false;

        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.NextTurn();
        }
    }

    private Vector3 GetFlatPosition(Vector3 targetPos) => new Vector3(targetPos.x, transform.position.y, targetPos.z);

    public void Deselect()
    {
        if (SelectedUnit == this) SelectedUnit = null;
        if (blinkCoroutine != null) StopCoroutine(blinkCoroutine);
        SetAlpha(1f);

        StopMovementRangeHighlight();

        if (PlateManager.Instance != null)
        {
            PlateManager.Instance.SwitchGridMode(1);
        }
    }

    private void StartMovementRangeHighlight()
    {
        StopMovementRangeHighlight();
        CollectTargetsInRange();

        if (highlightedPlates.Count > 0 || highlightedDots.Count > 0)
        {
            rangeHighlightCoroutine = StartCoroutine(HighlightMovementRangeRoutine());
        }
    }

    private void StopMovementRangeHighlight()
    {
        if (rangeHighlightCoroutine != null)
        {
            StopCoroutine(rangeHighlightCoroutine);
            rangeHighlightCoroutine = null;
        }

        for (int i = 0; i < highlightedPlates.Count; i++)
        {
            if (highlightedPlates[i] != null)
            {
                highlightedPlates[i].ClearRangeHighlight();
            }
        }
        highlightedPlates.Clear();

        for (int i = 0; i < highlightedDots.Count; i++)
        {
            if (highlightedDots[i] != null)
            {
                highlightedDots[i].ClearRangeHighlight();
            }
        }
        highlightedDots.Clear();
    }

    private void CollectTargetsInRange()
    {
        highlightedPlates.Clear();
        highlightedDots.Clear();

        bool isBigUnit = unitData != null && unitData.unitSize == 2;

        if (isBigUnit)
        {
            Dot[] allDots = FindObjectsOfType<Dot>();
            for (int i = 0; i < allDots.Length; i++)
            {
                Dot dot = allDots[i];
                if (dot == null || !dot.gameObject.activeInHierarchy) continue;
                if (!IsInRange(dot.transform.position)) continue;
                if (dot.currentUnit != null && dot.currentUnit != this) continue;

                highlightedDots.Add(dot);
            }
        }
        else
        {
            Plate[] allPlates = FindObjectsOfType<Plate>();
            for (int i = 0; i < allPlates.Length; i++)
            {
                Plate plate = allPlates[i];
                if (plate == null || !plate.gameObject.activeInHierarchy) continue;
                if (!IsInRange(plate.transform.position)) continue;
                if (plate.currentUnit != null && plate.currentUnit != this) continue;

                highlightedPlates.Add(plate);
            }
        }
    }

    private IEnumerator HighlightMovementRangeRoutine()
    {
        Color baseYellow = new Color(1f, 0xEC / 255f, 0f, 1f); // #FFEC00

        while (true)
        {
            float t = (Mathf.Sin(Time.time * blinkSpeed) + 1f) * 0.5f;
            Color currentTint = Color.Lerp(baseYellow, moveRangeBlinkColor, t);

            for (int i = 0; i < highlightedPlates.Count; i++)
            {
                if (highlightedPlates[i] != null)
                {
                    highlightedPlates[i].SetRangeHighlightColor(currentTint);
                }
            }

            for (int i = 0; i < highlightedDots.Count; i++)
            {
                if (highlightedDots[i] != null)
                {
                    highlightedDots[i].SetRangeHighlightColor(currentTint);
                }
            }

            yield return null;
        }
    }

    private IEnumerator BlinkRoutine()
    {
        if (spriteRenderer == null) yield break;
        while (true)
        {
            for (float a = 1f; a >= 0.75f; a -= Time.deltaTime) { SetAlpha(a); yield return null; }
            for (float a = 0.75f; a <= 1f; a += Time.deltaTime) { SetAlpha(a); yield return null; }
        }
    }

    private void SetAlpha(float a)
    {
        if (spriteRenderer == null) return;
        Color c = spriteRenderer.color;
        spriteRenderer.color = new Color(c.r, c.g, c.b, a);
    }
}