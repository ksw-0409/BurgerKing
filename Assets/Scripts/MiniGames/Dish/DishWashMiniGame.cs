using System;
using System.Collections;
using UnityEngine;

namespace BurgerCoop.MiniGames
{
    // 설거지: 별이 없는 병목 장치. 외부에서 정한 접시 수가 설거지통에 한꺼번에 들어 있고,
    // 마우스는 화면 어디서든 자유롭게 움직인다. 접시 근처에서 누른 채 문지른 거리만큼 그 접시의 얼룩이 지워지며,
    // 다 깨끗해진 접시는 더 이상 오르지 않는다. 모든 접시가 깨끗해지면 끝난다.
    public class DishWashMiniGame : MonoBehaviour, IMiniGame
    {
        [SerializeField] private DishWashSettings settings;
        [SerializeField] private DishWashView view;
        [SerializeField] private DishScrubInput input;
        [Tooltip("드래그 거리(픽셀) 몇 마다 거품 하나를 낼지")]
        [SerializeField, Min(1f)] private float distancePerBubble = 45f;

        private DishWashLogic logic;
        private DishLog log;
        private float elapsed;   // 미니게임이 돈 시간 (Time.deltaTime 합)
        private int injectedPlates;
        private float initialProgress;
        private bool hasInitialProgress;

        private bool running;
        private bool finishing;
        private int stickySlot = -1;       // 문지르던 접시: 겹친 접시 사이에서 오락가락하지 않도록 유지
        private int prevSlot = -1;
        private bool hasPrevPointer;
        private Vector2 prevLocal;
        private float bubbleBudget;
        private Camera uiCamera;

        public MiniGameType Type => MiniGameType.Dish;
        public event Action<MiniGameResult> Completed;
        public MiniGameLog Log => log;
        public DishWashSettings Settings => settings;   // 호스트가 재현 검증기를 만들 때 읽는다

        // 진행도가 바뀔 때마다 (진행도 0~1, 닦은 접시 수). 메인씬/서버가 싱크대 게이지를 동기화할 때 구독한다.
        public event Action<float, int> ProgressChanged;

        public float Progress01 => logic != null ? logic.Progress01 : 0f;
        public int PlatesCleaned => logic != null ? logic.PlatesCleaned : 0;

        // 처낸 주문만큼의 더러운 접시 수. Begin 전에 호출한다. (안 부르면 설정의 기본값)
        public void SetDirtyPlates(int count) => injectedPlates = count;

        // 중간에 그만뒀던 싱크대를 이어 닦을 때, 저장해 둔 진행도(0~1)를 Begin 전에 넘긴다.
        // 접시별 상태를 정확히 복원하려면 Begin 후 SetPlateClean을 쓴다.
        public void SetInitialProgress(float progress01)
        {
            initialProgress = progress01;
            hasInitialProgress = true;
        }

        public void Begin()
        {
            int total = injectedPlates > 0 ? injectedPlates : settings.defaultDirtyPlates;
            int slots = Mathf.Min(total, Mathf.Min(settings.maxVisiblePlates, view.Capacity));
            logic = new DishWashLogic(total, slots, settings.WorkPerPlate, settings.maxStepPerFrame);
            if (hasInitialProgress) logic.SetProgress(initialProgress);
            log = new DishLog { Plates = total };
            elapsed = 0f;

            var canvas = view.GetComponentInParent<Canvas>();
            uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

            RefreshView();

            running = true;
            finishing = false;
            stickySlot = -1;
            prevSlot = -1;
            hasPrevPointer = false;
            bubbleBudget = 0f;

            if (logic.IsFinished) StartCoroutine(FinishRoutine());   // 닦을 접시가 없으면 바로 끝
        }

        // 접시 하나의 청결도(0~1)를 직접 복원한다. Begin 이후에 호출한다.
        public void SetPlateClean(int slot, float clean01)
        {
            if (logic == null) return;
            logic.SetSlotProgress(slot, clean01);
            RefreshView();
        }

        // 완료 이벤트 없이 멈춘다. 진행도는 Progress01 / PlatesCleaned로 읽어 갈 수 있다.
        public void Cancel()
        {
            StopAllCoroutines();
            running = false;
        }

        private void RefreshView()
        {
            view.Setup(logic.SlotCount);
            for (int i = 0; i < logic.SlotCount; i++)
            {
                view.SetSlotClean(i, logic.SlotClean01(i));
                if (logic.IsSlotClean(i)) view.HideSlot(i);   // 이미 깨끗한 접시는 처음부터 안 보인다
            }
            view.SetOverall(logic.Progress01, logic.PlatesRemaining);
        }

        private void Update()
        {
            if (!running || finishing) return;

            elapsed += Time.deltaTime;
            log.PlaySeconds = elapsed;

            if (!input.TryGetPointer(out Vector2 screenPos, out bool held))
            {
                view.UpdateSponge(default, false, false);
                return;
            }

            // 설거지통 로컬 좌표. 통 밖이어도 계산되므로 마우스는 화면 어디든 갈 수 있다.
            RectTransformUtility.ScreenPointToLocalPointInRectangle(view.ScrubArea, screenPos, uiCamera, out Vector2 local);

            // 포인터 근처의 더러운 접시 (누르지 않아도 가리키면 강조된다)
            int slot = FindSlot(local);
            stickySlot = slot;
            bool scrubbing = held && slot >= 0;
            view.SetActiveSlot(slot);

            // 같은 접시 위에서 연속으로 움직인 구간만 그 접시의 수치로 인정한다
            if (scrubbing && hasPrevPointer && prevSlot == slot)
            {
                float counted = logic.AddScrub(slot, Vector2.Distance(local, prevLocal));
                if (counted > 0f)
                {
                    log.AddFrame(elapsed, counted);
                    bubbleBudget += counted / distancePerBubble;
                    int bubbles = Mathf.FloorToInt(bubbleBudget);
                    if (bubbles > 0)
                    {
                        view.EmitBubbles(local, bubbles);
                        bubbleBudget -= bubbles;
                    }

                    view.SetSlotClean(slot, logic.SlotClean01(slot));
                    view.SetOverall(logic.Progress01, logic.PlatesRemaining);
                    ProgressChanged?.Invoke(logic.Progress01, logic.PlatesCleaned);

                    if (logic.IsSlotClean(slot))
                    {
                        view.PopSlot(slot);
                        stickySlot = -1;
                        scrubbing = false;   // 이 접시는 끝났으니, 다음 접시는 새로 문질러야 오른다
                    }
                }
            }

            hasPrevPointer = scrubbing;
            prevSlot = scrubbing ? slot : -1;
            prevLocal = local;
            view.UpdateSponge(local, true, scrubbing);

            if (logic.IsFinished) StartCoroutine(FinishRoutine());
        }

        // 포인터 근처(접시 반경 + 여유)에 있는 더러운 접시 중 가장 가까운 것. 없으면 -1.
        // 직전에 문지르던 접시가 아직 더럽고 근처라면 계속 그 접시를 쓴다.
        private int FindSlot(Vector2 local)
        {
            if (stickySlot >= 0 && !logic.IsSlotClean(stickySlot) &&
                Vector2.Distance(local, view.PlatePosition(stickySlot)) <= view.PlateReach(stickySlot))
                return stickySlot;

            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < logic.SlotCount; i++)
            {
                if (logic.IsSlotClean(i)) continue;   // 이미 깨끗한 접시는 대상이 아니다
                float d = Vector2.Distance(local, view.PlatePosition(i));
                if (d <= view.PlateReach(i) && d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best;
        }

        private IEnumerator FinishRoutine()
        {
            if (finishing) yield break;
            finishing = true;
            running = false;

            yield return view.PlayFinish();
            yield return new WaitForSeconds(settings.finishHold);
            Completed?.Invoke(new MiniGameResult(MiniGameType.Dish, 0, 1f, logic.TotalPlates, log));
        }

        private void OnDestroy() => running = false;
    }
}
