using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BurgerCoop.MiniGames
{
    public class StackMiniGame : MonoBehaviour, IMiniGame
    {
        [SerializeField] private StackAssemblySettings settings;
        [Tooltip("SetRecipe로 따로 주입하지 않았을 때 쓰는 기본 레시피")]
        [SerializeField] private StackRecipe defaultRecipe;
        [SerializeField] private StackAssemblyView view;
        [Tooltip("숫자키로 재료를 고르는 입력. 기본은 꺼져 있고 드래그 앤 드롭만 쓴다")]
        [SerializeField] private StackIngredientInput input;
        [SerializeField] private bool allowKeyboard = false;

        private StackAssemblyLogic logic;
        private StackLog log;
        private IList<IngredientType> injectedRecipe;
        private bool running;
        private bool finishing;

        public MiniGameType Type => MiniGameType.Stack;
        public event Action<MiniGameResult> Completed;
        public MiniGameLog Log => log;
        // 호스트가 재현 검증기를 만들 때 읽는다. 재료 사용 제한은 뷰의 슬롯 값이다.
        public StackAssemblySettings Settings => settings;
        public StackAssemblyView View => view;

        // 주문서 시스템이 정한 레시피를 쓰고 싶을 때 Begin 전에 호출한다.
        public void SetRecipe(IList<IngredientType> recipe) => injectedRecipe = recipe;

        public void Begin()
        {
            IList<IngredientType> recipe = injectedRecipe ?? defaultRecipe.ingredients;

            logic = new StackAssemblyLogic(recipe, settings.timeLimit,
                settings.threeStarMaxDistance, settings.twoStarMaxDistance, settings.oneStarMaxDistance);
            log = new StackLog();

            for (int i = 0; i < view.SlotCount; i++)
                logic.SetUseLimit(view.TypeOf(i), view.GetMaxUses(i));

            view.ResetAll();
            view.ShowRecipe(logic.Recipe);

            finishing = false;
            running = true;
            view.SlotDropped += OnDropped;                       // 드래그 앤 드롭 (기본 입력)
            view.SlotClicked += OnChosen;                        // 뷰에서 클릭을 켠 경우에만 발생
            if (allowKeyboard && input != null) input.IngredientChosen += OnChosen;
        }

        public void Cancel()
        {
            StopAllCoroutines();
            Stop();
        }

        private void Update()
        {
            if (!running || finishing) return;

            logic.Tick(Time.deltaTime);
            view.SetTimeRemaining(logic.TimeRemaining01);
            if (logic.IsFinished) StartCoroutine(FinishRoutine());   // 시간 초과
        }

        // 클릭/숫자키 입력: 버튼 위치에서 접시로 던져 넣는다.
        private void OnChosen(int slotIndex)
        {
            if (!TryPush(slotIndex, out int stackIndex, out var type)) return;
            if (type == IngredientType.TopBun) { StartCoroutine(FinishRoutine()); return; }   // 윗빵 = 덮고 끝

            view.Place(stackIndex, slotIndex, logic.IsMatchAt(stackIndex));
            AfterPush(slotIndex, type);
        }

        // 드래그 앤 드롭: 놓은 자리에서 접시 가운데로 자리 잡는다. 거절되면 뷰가 재료를 원래 자리로 돌려보낸다.
        private void OnDropped(int slotIndex, Vector2 dropLocal)
        {
            if (!TryPush(slotIndex, out int stackIndex, out var type)) return;
            if (type == IngredientType.TopBun)
            {
                view.ConsumeDrop();                 // 끌던 윗빵은 사라지고, 위에서 윗빵이 떨어지며 덮는다
                StartCoroutine(FinishRoutine());
                return;
            }

            view.Place(stackIndex, slotIndex, logic.IsMatchAt(stackIndex), dropLocal);
            AfterPush(slotIndex, type);
        }

        private bool TryPush(int slotIndex, out int stackIndex, out IngredientType type)
        {
            stackIndex = 0;
            type = default;
            if (!running || finishing || slotIndex < 0 || slotIndex >= view.SlotCount) return false;

            stackIndex = logic.Count;
            type = view.TypeOf(slotIndex);
            float time = logic.Elapsed;
            if (!logic.Push(type)) return false;   // 이미 다 쓴 재료거나 끝났으면 거절
            log.Pushes.Add(new StackPush(type, time));
            return true;
        }

        private void AfterPush(int slotIndex, IngredientType type)
        {
            if (!logic.IsAvailable(type)) view.SetSlotExhausted(slotIndex, true);

            // 쓸 수 있는 재료가 하나도 안 남았는데 레시피가 안 찼으면 그 상태로 끝낸다 (진행 불능 방지)
            if (!logic.IsFinished && !AnyIngredientLeft()) logic.ForceFinish();

            if (logic.IsFinished) StartCoroutine(FinishRoutine());
        }

        private bool AnyIngredientLeft()
        {
            for (int i = 0; i < view.SlotCount; i++)
                if (logic.IsAvailable(view.TypeOf(i))) return true;
            return false;
        }

        private IEnumerator FinishRoutine()
        {
            if (finishing) yield break;
            finishing = true;
            Stop();
            view.SetInteractable(false);

            yield return view.WaitForFlights();
            view.MarkMissing(logic.Count);
            yield return view.PlayFinish(logic.Count);
            // 별이 뜨는 동안 Space → 연출 건너뛰고 최종 별 표시, 한 번 더 Space → 바로 닫기
            int stars = logic.Stars;
            yield return ResultFlow.PlayStarsSkippable(this, view.PlayStars(stars),
                () => view.ShowStarsInstant(stars), settings.resultHold);

            log.TimedOut = logic.TimedOut;
            var result = logic.GetResult();
            result.log = log;
            Completed?.Invoke(result);
        }

        private void Stop()
        {
            running = false;
            if (input != null) input.IngredientChosen -= OnChosen;
            if (view != null)
            {
                view.SlotClicked -= OnChosen;
                view.SlotDropped -= OnDropped;
            }
        }

        private void OnDestroy() => Stop();
    }
}
