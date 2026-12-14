using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class Unit : MonoBehaviour
{
    [Header("Данные и ссылки")]
    public Animator animator;
    public UnitData unitData;
    public float moveSpeed = 5f;
    public Plate currentPlate;
    public Dot currentDot; // Для юнита с unitSize == 2
    public Transform attackRange;
    public Transform movementRange;
    public BoxCollider modelCollider;
    public bool isMoving;
    public bool isAttackMode;
    public bool isMoveMode;

    [Header("Здоровье и UI")]
    public GameObject bugCanvas;
    public TMP_Text healthText;
    public float currentHealth;

    [Header("Подсветка и состояния")]
    public Color moveRangeBlinkColor = new Color(0.2f, 1f, 0.35f, 1f);
    public Color attackTargetBlinkColor = new Color(1f, 0.25f, 0.25f, 1f);
    public float blinkSpeed = 2f;
    public float attackAnimDuration = 0.8f;
    public float pushDelay = 0.5f;
    public float ghostAlpha = 0.4f;

    public static Unit SelectedUnit { get; private set; }

    private SpriteRenderer spriteRenderer;
    private Collider rangeCollider;
    private Collider moveRangeCollider;
    private bool isGhost;

    private Coroutine blinkCoroutine;
    private Coroutine rangeHighlightCoroutine;
    private Coroutine attackHighlightCoroutine;

    private readonly List<Plate> highlightedPlates = new List<Plate>();
    private readonly List<Dot> highlightedDots = new List<Dot>();
    private readonly List<Unit> attackableTargets = new List<Unit>();

    private bool IsFatBug => unitData != null && unitData.unitSize == 2;

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (modelCollider == null) modelCollider = GetComponentInChildren<BoxCollider>();
        if (attackRange != null) rangeCollider = attackRange.GetComponent<Collider>();
        if (movementRange != null) moveRangeCollider = movementRange.GetComponent<Collider>();
    }

    private void Start()
    {
        currentHealth = unitData != null ? Mathf.Max(1f, unitData.health) : 1f;
        UpdateHealthUI();
        SetHealthVisible(false);

        if (IsFatBug && currentDot != null)
        {
            currentDot.SetUnit(this);
            transform.position = GetFlatPosition(currentDot.transform.position);
        }
        else if (currentPlate != null)
        {
            currentPlate.currentUnit = this;
            transform.position = GetFlatPosition(currentPlate.transform.position);
        }

        RefreshAllHealthVisibility();
    }

    private void Update()
    {
        if (!isAttackMode || isMoving || !Input.GetMouseButtonDown(0) || Camera.main == null) return;

        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 200f);

        for (int i = 0; i < hits.Length; i++)
        {
            Unit clickedUnit = hits[i].collider.GetComponentInParent<Unit>();
            if (clickedUnit != null && clickedUnit != this)
            {
                TryAttackTarget(clickedUnit);
                break;
            }
        }
    }

    private void OnMouseDown()
    {
        if (isMoving || (TurnManager.Instance && TurnManager.Instance.CurrentUnit != this)) return;

        if (isAttackMode && SelectedUnit == this)
        {
            StartTurnIdle();
            return;
        }

        if (SelectedUnit != null && SelectedUnit != this && SelectedUnit.isAttackMode)
        {
            SelectedUnit.TryAttackTarget(this);
            return;
        }

        StartTurnIdle();
    }

    // Нейтральное состояние хода: жук только слегка мигает и ждёт выбора действия
    public void StartTurnIdle()
    {
        if (SelectedUnit != null && SelectedUnit != this)
            SelectedUnit.Deselect();

        SelectedUnit = this;
        isAttackMode = false;
        isMoveMode = false;

        StopRoutine(ref attackHighlightCoroutine);
        ClearAttackTargetsTint();
        StopMovementRangeHighlight();

        if (PlateManager.Instance != null)
            PlateManager.Instance.SwitchGridMode(1);

        if (!isMoving)
            RestartCoroutine(ref blinkCoroutine, BlinkRoutine());

        RefreshAllHealthVisibility();
    }

    public void SelectUnit()
    {
        StartTurnIdle();
    }

    public void Deselect()
    {
        isAttackMode = false;
        isMoveMode = false;

        StopRoutine(ref attackHighlightCoroutine);
        ClearAttackTargetsTint();
        StopMovementRangeHighlight();

        if (SelectedUnit == this) SelectedUnit = null;
        StopRoutine(ref blinkCoroutine);

        SetAlpha(isGhost ? ghostAlpha : 1f);

        if (PlateManager.Instance != null)
            PlateManager.Instance.SwitchGridMode(1);

        RefreshAllHealthVisibility();
    }

    public void SetGhostState(bool state)
    {
        isGhost = state;
        if (modelCollider == null) modelCollider = GetComponentInChildren<BoxCollider>();
        if (modelCollider != null) modelCollider.enabled = !state;
        SetAlpha(state ? ghostAlpha : 1f);
    }

    // --- ЗДОРОВЬЕ И ВИДИМОСТЬ UI ---

    public void ReceivePush(float damage = 1f)
    {
        currentHealth = Mathf.Max(0f, currentHealth - Mathf.Max(0f, damage));
        UpdateHealthUI();

        if (currentHealth <= 0f)
        {
            if (currentPlate != null && currentPlate.currentUnit == this)
                currentPlate.currentUnit = null;

            if (currentDot != null && currentDot.currentUnit == this)
                currentDot.ClearUnit();

            if (TurnManager.Instance != null)
                TurnManager.Instance.RemoveUnit(this);

            gameObject.SetActive(false);
            RefreshAllHealthVisibility();
            return;
        }

        if (animator != null && gameObject.activeInHierarchy)
            StartCoroutine(PushDelayRoutine(pushDelay));
    }

    private void UpdateHealthUI()
    {
        if (healthText != null)
            healthText.text = Mathf.CeilToInt(currentHealth).ToString();
    }

    public void SetHealthVisible(bool visible)
    {
        if (bugCanvas != null)
            bugCanvas.SetActive(visible);
    }

    public static void RefreshAllHealthVisibility()
    {
        Unit active = TurnManager.Instance != null ? TurnManager.Instance.CurrentUnit : SelectedUnit;
        Unit[] allUnits = FindObjectsOfType<Unit>();

        for (int i = 0; i < allUnits.Length; i++)
        {
            Unit u = allUnits[i];
            if (u == null) continue;

            bool isActive = active != null && u == active;
            bool isThreatened = active != null && active.isAttackMode && active.attackableTargets.Contains(u);

            u.SetHealthVisible(u.gameObject.activeInHierarchy && (isActive || isThreatened));
        }
    }

    private IEnumerator PushDelayRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (animator != null)
        {
            animator.ResetTrigger("pushed");
            animator.SetTrigger("pushed");
        }
    }

    // --- АТАКА ---

    public void ToggleAttackMode()
    {
        if (isMoving) return;

        if (isAttackMode)
        {
            StartTurnIdle();
        }
        else
        {
            EnterAttackMode();
        }
    }

    public void EnterAttackMode()
    {
        if (isMoving) return;

        SelectedUnit = this;
        isAttackMode = true;
        isMoveMode = false;

        StopMovementRangeHighlight();
        if (PlateManager.Instance != null)
            PlateManager.Instance.SwitchGridMode(1);

        CollectAttackTargets();
        RestartCoroutine(ref attackHighlightCoroutine, HighlightAttackTargetsRoutine());
        RefreshAllHealthVisibility();
    }

    public void ExitAttackMode(bool restoreMoveRange = false)
    {
        isAttackMode = false;
        StopRoutine(ref attackHighlightCoroutine);
        ClearAttackTargetsTint();

        if (restoreMoveRange && SelectedUnit == this && isMoveMode)
            StartMovementRangeHighlight();

        RefreshAllHealthVisibility();
    }

    public void TryAttackTarget(Unit target)
    {
        if (!isAttackMode || isMoving || attackableTargets.Count == 0) return;

        if (IsFatBug)
        {
            StartCoroutine(AttackRoutine(new List<Unit>(attackableTargets)));
            return;
        }

        if (target == null || target == this || !attackableTargets.Contains(target)) return;
        StartCoroutine(AttackRoutine(new List<Unit> { target }));
    }

    private IEnumerator AttackRoutine(List<Unit> targets)
    {
        isMoving = true;
        isAttackMode = false;
        isMoveMode = false;

        StopRoutine(ref blinkCoroutine);
        SetAlpha(isGhost ? ghostAlpha : 1f);

        StopRoutine(ref attackHighlightCoroutine);
        ClearAttackTargetsTint();

        if (targets.Count > 0 && targets[0] != null)
            FaceTarget(targets[0].transform.position.x);

        if (animator != null)
        {
            animator.ResetTrigger("attack");
            animator.SetTrigger("attack");
        }

        float dmg = unitData != null ? Mathf.Max(0f, unitData.damage) : 1f;
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] != null)
                targets[i].ReceivePush(dmg);
        }

        yield return new WaitForSeconds(Mathf.Max(0.1f, attackAnimDuration));

        if (animator != null) animator.ResetTrigger("attack");
        if (spriteRenderer != null) spriteRenderer.flipX = false;

        isMoving = false;
        StartTurnIdle();
    }

    private void CollectAttackTargets()
    {
        attackableTargets.Clear();
        if (attackRange == null) return;
        if (rangeCollider == null) rangeCollider = attackRange.GetComponent<Collider>();
        if (rangeCollider == null) return;

        Unit[] allUnits = FindObjectsOfType<Unit>();
        for (int i = 0; i < allUnits.Length; i++)
        {
            Unit u = allUnits[i];
            if (u == null || u == this || !u.gameObject.activeInHierarchy) continue;

            Collider targetCol = u.modelCollider != null ? u.modelCollider : u.GetComponentInChildren<Collider>();
            bool isInside = targetCol != null
                ? rangeCollider.bounds.Intersects(targetCol.bounds)
                : rangeCollider.bounds.Contains(new Vector3(u.transform.position.x, rangeCollider.bounds.center.y, u.transform.position.z));

            if (isInside) attackableTargets.Add(u);
        }
    }

    private void ClearAttackTargetsTint()
    {
        for (int i = 0; i < attackableTargets.Count; i++)
        {
            if (attackableTargets[i] != null && attackableTargets[i].spriteRenderer != null)
                attackableTargets[i].spriteRenderer.color = Color.white;
        }
        attackableTargets.Clear();
    }

    private IEnumerator HighlightAttackTargetsRoutine()
    {
        while (true)
        {
            float t = (Mathf.Sin(Time.time * blinkSpeed * 1.5f) + 1f) * 0.5f;
            Color currentTint = Color.Lerp(Color.white, attackTargetBlinkColor, t);

            for (int i = 0; i < attackableTargets.Count; i++)
            {
                if (attackableTargets[i] != null && attackableTargets[i].spriteRenderer != null)
                    attackableTargets[i].spriteRenderer.color = currentTint;
            }
            yield return null;
        }
    }

    // --- ПЕРЕМЕЩЕНИЕ ---

    public void ToggleMoveMode()
    {
        if (isMoving) return;

        if (isMoveMode)
        {
            StartTurnIdle();
        }
        else
        {
            EnterMoveMode();
        }
    }

    public void EnterMoveMode()
    {
        if (isMoving) return;

        isAttackMode = false;
        isMoveMode = true;

        StopRoutine(ref attackHighlightCoroutine);
        ClearAttackTargetsTint();

        SelectedUnit = this;

        if (PlateManager.Instance && unitData)
            PlateManager.Instance.SwitchGridMode(unitData.unitSize);

        RestartCoroutine(ref blinkCoroutine, BlinkRoutine());
        StartMovementRangeHighlight();
        RefreshAllHealthVisibility();
    }

    public void MoveToPlate(Plate targetPlate)
    {
        if (isMoving || !isMoveMode || targetPlate == null || (targetPlate.currentUnit != null && targetPlate.currentUnit != this)) return;
        if (!IsInRange(targetPlate.transform.position)) return;

        isMoveMode = false;
        StopMovementRangeHighlight();

        StartCoroutine(MoveRoutine(targetPlate.transform.position, () =>
        {
            if (currentPlate != null) currentPlate.currentUnit = null;
            currentPlate = targetPlate;
            currentPlate.currentUnit = this;
        }));
    }

    public void MoveToDot(Dot targetDot)
    {
        if (isMoving || !isMoveMode || targetDot == null || (targetDot.currentUnit != null && targetDot.currentUnit != this)) return;
        if (!IsInRange(targetDot.transform.position)) return;

        isMoveMode = false;
        StopMovementRangeHighlight();

        StartCoroutine(MoveRoutine(targetDot.transform.position, () =>
        {
            if (currentDot != null) currentDot.ClearUnit();
            currentDot = targetDot;
            currentDot.SetUnit(this);
        }));
    }

    private IEnumerator MoveRoutine(Vector3 targetPos, System.Action onComplete)
    {
        isMoving = true;
        StopRoutine(ref blinkCoroutine);
        SetAlpha(isGhost ? ghostAlpha : 1f);

        Vector3 destination = GetFlatPosition(targetPos);

        FaceTarget(destination.x);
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
        StartTurnIdle();
    }

    private void StartMovementRangeHighlight()
    {
        StopMovementRangeHighlight();
        CollectMovementTargets();

        if (highlightedPlates.Count > 0 || highlightedDots.Count > 0)
            RestartCoroutine(ref rangeHighlightCoroutine, HighlightMovementRangeRoutine());
    }

    private void StopMovementRangeHighlight()
    {
        StopRoutine(ref rangeHighlightCoroutine);

        for (int i = 0; i < highlightedPlates.Count; i++)
        {
            if (highlightedPlates[i] != null) highlightedPlates[i].ClearRangeHighlight();
        }
        highlightedPlates.Clear();

        for (int i = 0; i < highlightedDots.Count; i++)
        {
            if (highlightedDots[i] != null) highlightedDots[i].ClearRangeHighlight();
        }
        highlightedDots.Clear();
    }

    private void CollectMovementTargets()
    {
        highlightedPlates.Clear();
        highlightedDots.Clear();

        if (IsFatBug)
        {
            Dot[] allDots = FindObjectsOfType<Dot>();
            for (int i = 0; i < allDots.Length; i++)
            {
                Dot dot = allDots[i];
                if (dot != null && dot.gameObject.activeInHierarchy && IsInRange(dot.transform.position) && (dot.currentUnit == null || dot.currentUnit == this))
                    highlightedDots.Add(dot);
            }
        }
        else
        {
            Plate[] allPlates = FindObjectsOfType<Plate>();
            for (int i = 0; i < allPlates.Length; i++)
            {
                Plate plate = allPlates[i];
                if (plate != null && plate.gameObject.activeInHierarchy && IsInRange(plate.transform.position) && (plate.currentUnit == null || plate.currentUnit == this))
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
                if (highlightedPlates[i] != null) highlightedPlates[i].SetRangeHighlightColor(currentTint);
            }
            for (int i = 0; i < highlightedDots.Count; i++)
            {
                if (highlightedDots[i] != null) highlightedDots[i].SetRangeHighlightColor(currentTint);
            }
            yield return null;
        }
    }

    // --- ВСПОМОГАТЕЛЬНОЕ ---

    private bool IsInRange(Vector3 targetPos)
    {
        if (movementRange == null) return true;
        if (moveRangeCollider == null) moveRangeCollider = movementRange.GetComponent<Collider>();
        if (moveRangeCollider == null) return true;
        return moveRangeCollider.bounds.Contains(new Vector3(targetPos.x, moveRangeCollider.bounds.center.y, targetPos.z));
    }

    private void FaceTarget(float targetX)
    {
        if (spriteRenderer != null && targetX != transform.position.x)
            spriteRenderer.flipX = targetX > transform.position.x;
    }

    private Vector3 GetFlatPosition(Vector3 targetPos) => new Vector3(targetPos.x, transform.position.y, targetPos.z);

    private void StopRoutine(ref Coroutine routine)
    {
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
    }

    private void RestartCoroutine(ref Coroutine routine, IEnumerator nextRoutine)
    {
        StopRoutine(ref routine);
        routine = StartCoroutine(nextRoutine);
    }

    private IEnumerator BlinkRoutine()
    {
        if (spriteRenderer == null) yield break;

        float speed = 0.4f;
        float minAlpha = 0.85f;

        while (true)
        {
            if (isGhost)
            {
                SetAlpha(ghostAlpha);
                yield return null;
                continue;
            }

            for (float a = 1f; a >= minAlpha; a -= Time.deltaTime * speed)
            {
                if (isGhost) break;
                SetAlpha(a);
                yield return null;
            }
            for (float a = minAlpha; a <= 1f; a += Time.deltaTime * speed)
            {
                if (isGhost) break;
                SetAlpha(a);
                yield return null;
            }
        }
    }

    private void SetAlpha(float a)
    {
        if (spriteRenderer == null) return;
        Color c = spriteRenderer.color;
        spriteRenderer.color = new Color(c.r, c.g, c.b, a);
    }
}