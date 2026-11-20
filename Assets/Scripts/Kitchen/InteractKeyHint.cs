using UnityEngine;

namespace BurgerCoop.Kitchen
{
    // 지금 누를 수 있는 키(E: 물건 집기/놓기, SPACE: 장소 사용)를 머리 위에 키캡 그림으로 띄운다.
    // PlayerInteractor가 고른 대상을 읽기만 한다. 상대 캐릭터는 PlayerInteractor가 꺼져 있어 띄우지 않는다.
    [RequireComponent(typeof(PlayerInteractor))]
    public class InteractKeyHint : MonoBehaviour
    {
        private const int SortingOrder = 30;   // 들고 있는 물건 아이콘(21~)보다 앞

        [SerializeField] private Sprite keyE;
        [SerializeField] private Sprite keySpace;
        [Tooltip("빈손일 때 캐릭터 중심에서 키까지의 높이 (월드 단위)")]
        [SerializeField] private float height = 1.0f;
        [Tooltip("물건을 들었을 때 들고 있는 아이콘 위로 더 올릴 높이 (월드 단위)")]
        [SerializeField] private float heldExtraHeight = 0.55f;
        [Tooltip("접시를 겹쳐 들 때 한 장마다 더 올릴 높이. HeldItemIcon의 stackStep과 맞춘다")]
        [SerializeField, Min(0f)] private float heldStackStep = 0.1f;
        [Tooltip("키 그림 높이 (월드 단위)")]
        [SerializeField, Min(0.05f)] private float size = 0.7f;
        [Tooltip("두 키를 함께 띄울 때 사이 간격 (월드 단위)")]
        [SerializeField, Min(0f)] private float gap = 0.06f;
        [Tooltip("위아래로 까딱이는 폭 (월드 단위)")]
        [SerializeField, Min(0f)] private float bobAmplitude = 0.05f;
        [SerializeField, Min(0.05f)] private float bobPeriod = 0.8f;

        private PlayerInteractor interactor;
        private SpriteRenderer eView;
        private SpriteRenderer spaceView;

        private void Awake()
        {
            interactor = GetComponent<PlayerInteractor>();
            eView = CreateView("KeyHint_E", keyE);
            spaceView = CreateView("KeyHint_Space", keySpace);
        }

        private SpriteRenderer CreateView(string name, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var view = go.AddComponent<SpriteRenderer>();
            view.sprite = sprite;
            view.sortingOrder = SortingOrder;
            view.enabled = false;
            return view;
        }

        private void LateUpdate()
        {
            bool showE = false, showSpace = false;
            if (interactor.enabled)
            {
                var spot = interactor.SpotTarget;
                showE = spot != null && spot.CanUse(interactor.Avatar);
                showSpace = interactor.Target != null && interactor.TargetAvailable;
            }

            eView.enabled = showE && keyE != null;
            spaceView.enabled = showSpace && keySpace != null;
            if (!eView.enabled && !spaceView.enabled) return;

            Layout();
        }

        // 둘 다 보이면 E를 왼쪽, SPACE를 오른쪽에 나란히 두고 묶음 전체를 가운데에 맞춘다.
        private void Layout()
        {
            // 두 키 그림은 높이가 같다. 보이는 쪽 그림 높이로 화면 크기를 맞춘다.
            Sprite reference = eView.enabled ? keyE : keySpace;
            float scale = size / Mathf.Max(reference.bounds.size.y, 0.0001f);
            float pixel = scale / reference.pixelsPerUnit;   // 그림 1칸의 월드 크기
            float eWidth = eView.enabled ? Width(keyE, scale) : 0f;
            float spaceWidth = spaceView.enabled ? Width(keySpace, scale) : 0f;
            float total = eWidth + spaceWidth + (eView.enabled && spaceView.enabled ? gap : 0f);

            float y = CurrentHeight() + Bob(pixel);
            float left = -total * 0.5f;
            if (eView.enabled) Place(eView, left + eWidth * 0.5f, y, scale);
            if (spaceView.enabled) Place(spaceView, left + total - spaceWidth * 0.5f, y, scale);
        }

        private float CurrentHeight()
        {
            var held = interactor.Avatar.HeldStack;
            if (held.IsEmpty) return height;
            return height + heldExtraHeight + heldStackStep * Mathf.Max(held.Count - 1, 0);
        }

        // 도트가 번지지 않게 그림 1칸 단위로 끊어 움직인다.
        private float Bob(float pixel)
        {
            float wave = Mathf.Sin(Time.time / bobPeriod * Mathf.PI * 2f) * bobAmplitude;
            return Mathf.Round(wave / pixel) * pixel;
        }

        private static void Place(SpriteRenderer view, float x, float y, float scale)
        {
            view.transform.localPosition = new Vector3(x, y, 0f);
            view.transform.localScale = Vector3.one * scale;
        }

        private static float Width(Sprite sprite, float scale) => sprite.bounds.size.x * scale;
    }
}
