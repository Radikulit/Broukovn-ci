using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class TurnManager : MonoBehaviour
{
    public static TurnManager Instance { get; private set; }

    [Header("UI Настройки")]
    public Transform queueContainer;
    public GameObject unitIconPrefab;
    public int maxVisibleIcons = 6;
    public TongueController tongueController;

    [Header("События конца хода")]
    [Tooltip("Событие, вызываемое при завершении или пропуске хода")]
    public UnityEvent onTurnEnded;

    private List<Unit> masterTurnOrder = new List<Unit>();
    private Queue<Unit> currentRoundQueue = new Queue<Unit>();

    public Unit CurrentUnit { get; private set; }

    private void Awake() => Instance = this;

    private void Start() => Invoke(nameof(InitializeBattle), 0.1f);

    public void InitializeBattle()
    {
        masterTurnOrder = FindObjectsOfType<Unit>()
            .Where(u => u != null)
            .OrderByDescending(u => Random.Range(1, 7) + (u.unitData ? u.unitData.speed : 0))
            .ToList();

        StartNewRound();
    }

    private void StartNewRound()
    {
        masterTurnOrder.RemoveAll(u => u == null || !u.gameObject.activeInHierarchy || u.currentHealth <= 0f);

        currentRoundQueue.Clear();
        foreach (var unit in masterTurnOrder)
        {
            currentRoundQueue.Enqueue(unit);
        }

        if (currentRoundQueue.Count == 0)
        {
            CurrentUnit = null;
            UpdateTurnUI();
            return;
        }

        NextTurn();
    }

    public void NextTurn()
    {
        if (CurrentUnit != null)
        {
            onTurnEnded?.Invoke();
            CurrentUnit.Deselect();
        }

        while (currentRoundQueue.Count > 0)
        {
            Unit candidate = currentRoundQueue.Dequeue();
            if (candidate != null && candidate.gameObject.activeInHierarchy && candidate.currentHealth > 0f)
            {
                CurrentUnit = candidate;
                CurrentUnit.StartTurnIdle();
                UpdateTurnUI();
                Unit.RefreshAllHealthVisibility();
                return;
            }
        }

        // Если очередь опустела — начинаем новый раунд
        StartNewRound();
    }

    private void UpdateTurnUI()
    {
        if (!queueContainer || !unitIconPrefab) return;

        // 1. Очищаем старые листки
        foreach (Transform child in queueContainer)
        {
            Destroy(child.gameObject);
        }

        // 2. Собираем только тех, кто еще ходит в этом раунде
        List<Unit> remainingInThisRound = new List<Unit>();
        if (CurrentUnit != null) remainingInThisRound.Add(CurrentUnit);
        remainingInThisRound.AddRange(currentRoundQueue);

        // 3. Спавним листки
        foreach (var unit in remainingInThisRound)
        {
            CreateIcon(unit, unit == CurrentUnit);
        }

        // 4. Обновляем размер языка по оси Y
        if (tongueController != null)
        {
            tongueController.UpdateTongueSize(remainingInThisRound.Count);
        }
    }

    private void TriggerClickedButtonFlip()
    {
        if (EventSystem.current == null) return;

        GameObject currentButton = EventSystem.current.currentSelectedGameObject;
        if (currentButton == null) return;

        Animator btnAnimator = currentButton.GetComponent<Animator>();
        if (btnAnimator != null)
        {
            btnAnimator.ResetTrigger("flip");
            btnAnimator.SetTrigger("flip");
        }
    }

    public void PassTurn()
    {
        if (CurrentUnit != null && CurrentUnit.isMoving) return;
        TriggerClickedButtonFlip();
        NextTurn();
    }

    public void EnterAttackMode()
    {
        if (CurrentUnit != null && !CurrentUnit.isMoving)
        {
            TriggerClickedButtonFlip();
            CurrentUnit.ToggleAttackMode();
        }
    }

    public void EnterMoveMode()
    {
        if (CurrentUnit != null && !CurrentUnit.isMoving)
        {
            TriggerClickedButtonFlip();
            CurrentUnit.ToggleMoveMode();
        }
    }

    private void CreateIcon(Unit unit, bool isCurrent)
    {
        if (unit == null || unit.unitData == null || unit.unitData.unitIcon == null) return;

        GameObject iconObj = Instantiate(unitIconPrefab, queueContainer);
        Image img = iconObj.GetComponent<Image>();

        if (img != null)
        {
            img.sprite = unit.unitData.unitIcon;
            img.preserveAspect = true;
            img.color = isCurrent ? Color.white : new Color(0.6f, 0.6f, 0.6f, 0.75f);
        }

        if (isCurrent)
        {
            iconObj.transform.localScale = Vector3.one * 1.15f;
        }
    }
    public void RemoveUnit(Unit deadUnit)
    {
        if (deadUnit == null) return;

        masterTurnOrder.Remove(deadUnit);

        // Пересобираем очередь текущего раунда без умершего юнита
        var aliveInQueue = currentRoundQueue.Where(u => u != null && u != deadUnit && u.gameObject.activeInHierarchy && u.currentHealth > 0f).ToList();
        currentRoundQueue.Clear();
        foreach (var u in aliveInQueue)
        {
            currentRoundQueue.Enqueue(u);
        }

        if (CurrentUnit == deadUnit)
        {
            CurrentUnit = null;
            NextTurn();
        }
        else
        {
            UpdateTurnUI();
        }
    }
}