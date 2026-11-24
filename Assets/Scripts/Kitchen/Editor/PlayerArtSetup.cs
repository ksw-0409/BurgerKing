using System.Collections.Generic;
using System.IO;
using System.Linq;
using BurgerCoop.MiniGames;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace BurgerCoop.Kitchen.EditorTools
{
    // 플레이어 캐릭터 그림의 가져오기 설정, CharacterLook 에셋, Player 프리팹 연결을 한 번에 맞춘다.
    // 그림을 바꾸거나 새로 넣은 뒤 다시 실행하면 된다.
    public static class PlayerArtSetup
    {
        private const string ArtRoot = "Assets/Art/Player";
        private const string LookFolder = "Assets/Data/Kitchen";
        private const string PlayerPrefabPath = "Assets/Prefab/Kitchen/Player.prefab";

        // 타일(32px = 1칸)과 도트 크기를 맞춘다.
        private const int PixelsPerUnit = 32;
        private const int FrameSize = 64;
        // 그림 칸 아래에서 발끝까지의 빈 줄 수. 발끝을 충돌체 아래끝에 맞출 때 쓴다.
        private const int FeetPaddingPixels = 3;
        private const float ColliderBottom = -0.4f;
        // 발 기준으로 위치를 잡도록 칸 아래 가운데를 피벗으로 쓴다.
        private static readonly Vector2 FramePivot = new Vector2(0.5f, 0f);

        private struct CharacterArt
        {
            public PlayerCharacter Character;
            public string Folder;
            public string Prefix;   // 파일 이름 앞 번호 (Girl 1, Boy 2)

            public CharacterArt(PlayerCharacter character, string folder, string prefix)
            {
                Character = character;
                Folder = folder;
                Prefix = prefix;
            }
        }

        private const string ActivityIconSetPath = "Assets/Data/Kitchen/ActivityIconSet.asset";
        private const int IconFrameSize = 32;
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);

        private struct ActivityIconArt
        {
            public string File;
            public PlayerActivity[] Activities;

            public ActivityIconArt(string file, params PlayerActivity[] activities)
            {
                File = file;
                Activities = activities;
            }
        }

        // 칼질 아이콘은 빵 자르기와 다지기, 조이스틱 아이콘은 굽기, 쌓기, 설거지에 띄운다.
        private static readonly ActivityIconArt[] ActivityIcons =
        {
            new ActivityIconArt("Hambugi_Ic_Cook_Cook", PlayerActivity.PlayingBun, PlayerActivity.Chopping),
            new ActivityIconArt("Hambugi_Ic_Arcade_Play", PlayerActivity.PlayingPatty, PlayerActivity.PlayingStack, PlayerActivity.Washing),
        };

        private static readonly CharacterArt[] Characters =
        {
            new CharacterArt(PlayerCharacter.Boy, "Hambugi_Ch_Boy", "2"),
            new CharacterArt(PlayerCharacter.Girl, "Hambugi_Ch_Girl", "1"),
        };

        [MenuItem("Tools/Kitchen/Setup Player Art")]
        public static void Run()
        {
            var looks = new Dictionary<PlayerCharacter, CharacterLook>();
            foreach (var art in Characters)
            {
                ImportAll(art);
                looks[art.Character] = BuildLook(art);
            }

            WirePrefab(looks[PlayerCharacter.Boy], looks[PlayerCharacter.Girl], BuildActivityIcons());
            AssetDatabase.SaveAssets();
            Debug.Log("[PlayerArtSetup] 캐릭터 그림, CharacterLook, Player 프리팹을 맞췄습니다.");
        }

        private static string Folder(CharacterArt art) => $"{ArtRoot}/{art.Folder}";
        private static string IdlePath(CharacterArt art, int n) => $"{Folder(art)}/{art.Prefix}-{n}.png";
        private static string WalkPath(CharacterArt art, int n) => $"{Folder(art)}/{art.Prefix}-{n}-W.png";
        private static string SheetPath(CharacterArt art) => $"{Folder(art)}/{art.Prefix}.png";

        // 파일 번호 1~4가 FacingDirection(Down, Left, Right, Up) 순서다.
        private static int FileNumber(FacingDirection facing) => (int)facing + 1;

        private static void ImportAll(CharacterArt art)
        {
            for (int d = 0; d < CharacterLook.DirectionCount; d++)
            {
                int n = FileNumber((FacingDirection)d);
                ImportGrid(IdlePath(art, n), FrameSize, FramePivot, SpriteAlignment.BottomCenter);
                ImportGrid(WalkPath(art, n), FrameSize, FramePivot, SpriteAlignment.BottomCenter);
            }
            ImportGrid(SheetPath(art), FrameSize, FramePivot, SpriteAlignment.BottomCenter);
        }

        // 미니게임 중 머리 위 아이콘. 32x32 4프레임 애니메이션 그림이다.
        private static ActivityIconSet BuildActivityIcons()
        {
            foreach (var icon in ActivityIcons)
                ImportGrid(IconPath(icon.File), IconFrameSize, CenterPivot, SpriteAlignment.Center);

            var set = AssetDatabase.LoadAssetAtPath<ActivityIconSet>(ActivityIconSetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<ActivityIconSet>();
                AssetDatabase.CreateAsset(set, ActivityIconSetPath);
            }

            set.EditorAssign(ActivityIcons
                .Select(icon => new ActivityIconSet.Entry { activities = icon.Activities, frames = LoadFrames(IconPath(icon.File)) })
                .ToArray());
            EditorUtility.SetDirty(set);
            return set;
        }

        private static string IconPath(string file) => $"{ArtRoot}/Hambugi_Icon/{file}.png";

        // 칸 크기 격자로 나눈다. 칸마다 피벗이 같아야 애니메이션 중 그림이 흔들리지 않는다.
        private static void ImportGrid(string path, int frameSize, Vector2 pivot, SpriteAlignment alignment)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[PlayerArtSetup] 그림을 찾지 못했습니다: {path}");
                return;
            }

            var size = TextureSize(path, frameSize);
            int columns = Mathf.Max(1, size.x / frameSize);
            string baseName = Path.GetFileNameWithoutExtension(path);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            // 이미 있는 칸은 spriteID를 유지해 다른 곳의 참조가 끊기지 않게 한다.
            var existing = provider.GetSpriteRects().ToDictionary(r => r.name);
            var rects = new List<SpriteRect>();
            for (int i = 0; i < columns; i++)
            {
                string name = $"{baseName}_{i}";
                var rect = existing.TryGetValue(name, out var found) ? found : new SpriteRect { name = name, spriteID = GUID.Generate() };
                rect.rect = new Rect(i * frameSize, 0, frameSize, frameSize);
                rect.alignment = alignment;
                rect.pivot = pivot;
                rect.border = Vector4.zero;
                rects.Add(rect);
            }
            // 격자 밖으로 남는 예전 자동 분할 칸은 버린다.
            provider.SetSpriteRects(rects.ToArray());

            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            names?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));

            provider.Apply();
            importer.SaveAndReimport();
        }

        private static Vector2Int TextureSize(string path, int fallback)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            return texture != null ? new Vector2Int(texture.width, texture.height) : new Vector2Int(fallback, fallback);
        }

        private static Sprite[] LoadFrames(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderBy(s => s.rect.x)
                .ToArray();

        private static CharacterLook BuildLook(CharacterArt art)
        {
            string lookPath = $"{LookFolder}/{art.Character}Look.asset";
            var look = AssetDatabase.LoadAssetAtPath<CharacterLook>(lookPath);
            if (look == null)
            {
                look = ScriptableObject.CreateInstance<CharacterLook>();
                AssetDatabase.CreateAsset(look, lookPath);
            }

            for (int d = 0; d < CharacterLook.DirectionCount; d++)
            {
                var facing = (FacingDirection)d;
                int n = FileNumber(facing);
                var idle = LoadFrames(IdlePath(art, n)).FirstOrDefault();
                look.EditorAssign(facing, idle, LoadFrames(WalkPath(art, n)));
            }

            // 모음 그림의 첫 칸이 앞모습이다.
            look.EditorAssignPortrait(LoadFrames(SheetPath(art)).FirstOrDefault());
            EditorUtility.SetDirty(look);
            return look;
        }

        private static void WirePrefab(CharacterLook boy, CharacterLook girl, ActivityIconSet activityIcons)
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                // 임시 몸통에 붙어 있던 얼굴 표시는 그림으로 대신한다.
                var face = root.transform.Find("Face");
                if (face != null) Object.DestroyImmediate(face.gameObject);

                var bodyTransform = root.transform.Find("Body");
                var body = bodyTransform.GetComponent<SpriteRenderer>();
                body.color = Color.white;
                body.sprite = boy.Idle(FacingDirection.Down);
                bodyTransform.localScale = Vector3.one;
                // 칸 아래 빈 줄만큼 내려 발끝을 충돌체 아래끝에 맞춘다.
                bodyTransform.localPosition = new Vector3(0f, ColliderBottom - (float)FeetPaddingPixels / PixelsPerUnit, 0f);

                var animator = root.GetComponent<PlayerSpriteAnimator>();
                if (animator == null) animator = root.AddComponent<PlayerSpriteAnimator>();
                var so = new SerializedObject(animator);
                so.FindProperty("body").objectReferenceValue = body;
                so.FindProperty("boy").objectReferenceValue = boy;
                so.FindProperty("girl").objectReferenceValue = girl;
                so.ApplyModifiedPropertiesWithoutUndo();

                // 캐릭터 머리(약 1.35) 위로 들고 있는 물건과 키 안내를 올린다.
                SetFloat(root.GetComponent<HeldItemIcon>(), "height", 1.75f);
                SetFloat(root.GetComponent<InteractKeyHint>(), "height", 1.9f);

                var activityIcon = root.GetComponent<PlayerActivityIcon>();
                if (activityIcon == null) activityIcon = root.AddComponent<PlayerActivityIcon>();
                var iconSo = new SerializedObject(activityIcon);
                iconSo.FindProperty("icons").objectReferenceValue = activityIcons;
                iconSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void SetFloat(Object target, string property, float value)
        {
            if (target == null) return;
            var so = new SerializedObject(target);
            so.FindProperty(property).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
