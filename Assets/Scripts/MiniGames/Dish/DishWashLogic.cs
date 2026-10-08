using System;

namespace BurgerCoop.MiniGames
{
    // 유니티 의존이 없는 순수 로직. 접시(슬롯)마다 자기 청결도가 있고, 그 접시 근처에서 문지른 거리만큼만 오른다.
    // 다 깨끗해진 접시는 더 이상 오르지 않으며, 모든 접시가 깨끗해지면 끝난다.
    //
    // 화면에 한꺼번에 그릴 수 있는 접시 수(slotCount)보다 접시가 많으면, 슬롯 하나가 여러 장을 대표하도록
    // 슬롯당 작업량을 늘린다. 그래서 총 작업량은 항상 totalPlates x workPerPlate 로 같다.
    public class DishWashLogic
    {
        private readonly int totalPlates;
        private readonly int slotCount;
        private readonly float slotWork;     // 슬롯 하나를 깨끗이 하는 데 필요한 드래그 거리
        private readonly float maxStep;
        private readonly float[] work;
        private int cleanSlots;

        public int TotalPlates => totalPlates;
        public int SlotCount => slotCount;
        public float TotalWork => slotWork * slotCount;
        public bool IsFinished => cleanSlots >= slotCount;

        public float Progress01
        {
            get
            {
                if (slotCount == 0) return 1f;
                float sum = 0f;
                for (int i = 0; i < slotCount; i++) sum += work[i];
                return Math.Min(sum / TotalWork, 1f);
            }
        }

        // 지금까지 닦은 접시 수 (슬롯이 여러 장을 대표하면 진행도에 비례해 센다)
        public int PlatesCleaned => IsFinished ? totalPlates : Math.Min((int)(Progress01 * totalPlates), totalPlates);
        public int PlatesRemaining => totalPlates - PlatesCleaned;

        public DishWashLogic(int totalPlates, int slotCount, float workPerPlate, float maxStepPerFrame)
        {
            this.totalPlates = Math.Max(totalPlates, 0);
            this.slotCount = this.totalPlates == 0 ? 0 : Math.Max(1, Math.Min(slotCount, this.totalPlates));
            float perPlate = Math.Max(workPerPlate, 1f);
            slotWork = this.slotCount == 0 ? 0f : perPlate * this.totalPlates / this.slotCount;
            maxStep = Math.Max(maxStepPerFrame, 0f);
            work = new float[this.slotCount];
        }

        public bool IsSlotClean(int slot) => slot >= 0 && slot < slotCount && work[slot] >= slotWork;

        // 0 = 아주 더러움, 1 = 깨끗
        public float SlotClean01(int slot)
        {
            if (slot < 0 || slot >= slotCount) return 0f;
            return slotWork <= 0f ? 1f : Math.Min(work[slot] / slotWork, 1f);
        }

        // 이번 프레임에 slot번 접시 근처에서 움직인 거리. 인정된 거리를 돌려준다.
        // 음수/NaN/무한대, 이미 깨끗한 접시, 범위 밖 슬롯은 무시한다.
        public float AddScrub(int slot, float distance)
        {
            if (slot < 0 || slot >= slotCount) return 0f;
            if (IsSlotClean(slot)) return 0f;
            if (float.IsNaN(distance) || float.IsInfinity(distance) || distance <= 0f) return 0f;

            float counted = Math.Min(Math.Min(distance, maxStep), slotWork - work[slot]);
            work[slot] += counted;
            if (work[slot] >= slotWork)
            {
                work[slot] = slotWork;
                cleanSlots++;
            }
            return counted;
        }

        // 이어 닦기용: 접시 하나의 청결도를 복원한다.
        public void SetSlotProgress(int slot, float clean01)
        {
            if (slot < 0 || slot >= slotCount) return;
            float c = float.IsNaN(clean01) ? 0f : Math.Max(0f, Math.Min(clean01, 1f));
            work[slot] = c * slotWork;
            RecountClean();
        }

        // 이어 닦기용: 전체 진행도만 알 때, 앞 번호 접시부터 차례로 채워 복원한다.
        public void SetProgress(float progress01)
        {
            if (slotCount == 0) return;
            float p = float.IsNaN(progress01) ? 0f : Math.Max(0f, Math.Min(progress01, 1f));
            float remaining = p * TotalWork;
            for (int i = 0; i < slotCount; i++)
            {
                float w = Math.Min(slotWork, remaining);
                work[i] = w;
                remaining -= w;
            }
            RecountClean();
        }

        private void RecountClean()
        {
            cleanSlots = 0;
            for (int i = 0; i < slotCount; i++) if (work[i] >= slotWork) cleanSlots++;
        }
    }
}
