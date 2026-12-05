using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace BurgerCoop.Kitchen.EditorTools
{
    // 물건 그림 시트(Icon_HandlingFood2)를 32px 칸으로 잘라 이름을 붙이고, ItemIconSet에 연결한다.
    // 시트는 물건마다 위에서 본 그림(놓인 모습)과 옆에서 본 그림(들고 있는 모습)을 따로 그려 두었다.
    // 야채는 따로 받은 한 칸짜리 그림(Icon_HandlingFood, Icon_HandlingFood_-_)을 쓴다.
    // 그림을 다시 받으면 이 메뉴를 다시 실행하면 된다.
    public static class ItemIconArtSetup
    {
        private const string SheetPath = "Assets/Art/Icons/Icon_HandlingFood2.png";
        private const string VeggiePath = "Assets/Art/Icons/Icon_HandlingFood.png";
        private const string ChoppedVeggiePath = "Assets/Art/Icons/Icon_HandlingFood_-_.png";
        private const string IconSetPath = "Assets/Data/Kitchen/ItemIconSet.asset";

        private const int CellSize = 32;
        private const int PixelsPerUnit = 32;   // 타일(32px = 1칸)과 도트 크기를 맞춘다

        // 시트의 칸 이름. 위에서부터 줄, 왼쪽부터 열 순서이고 null은 빈 칸이다.
        // 시트의 양상추, 토마토와 도마, 쟁반 그림은 아직 쓰지 않지만 나중에 쓸 수 있게 같이 잘라 둔다.
        private static readonly string[][] SheetCells =
        {
            new[] { null, null, null, null, "bun_top", "meat_top" },
            new[] { "burger_top", "burger_side", "lettuce_side", "tomato_side", "bun_side", "meat_side" },
            new[] { "burger_plate_top", "burger_plate_side", "lettuce_board", "tomato_board", "bun_board", "meat_board" },
            new[] { "plate_top", "plate_side", null, "tomato_slice_top", "bun_cut_top", "patty_top" },
            new[] { "plate_dirty_top", "plate_dirty_side", "lettuce_chopped", "tomato_slice_side", "bun_cut_side", "patty_side" },
            new[] { "tray_top", "tray_side", "lettuce_chopped_board", "tomato_slice_board", "bun_cut_board", "patty_board" },
        };

        private struct ItemArt
        {
            public CarryItem Item;
            public string Placed;   // 놓인 모습 (탑다운)
            public string Held;     // 들고 있는 모습 (사이드뷰)

            public ItemArt(CarryItem item, string placed, string held)
            {
                Item = item;
                Placed = placed;
                Held = held;
            }
        }

        // 한 칸짜리 야채 그림. 시점이 하나뿐이라 놓인 모습과 들고 있는 모습에 같은 그림을 쓴다.
        private static readonly string[][] VeggieCells = { new[] { "veggie" } };
        private static readonly string[][] ChoppedVeggieCells = { new[] { "veggie_chopped" } };

        // 여기에 없는 물건은 ItemIconSet에서 건드리지 않는다.
        // 버거는 쌓을 때 접시를 쓰므로 접시에 담긴 그림을 쓴다.
        private static readonly ItemArt[] Items =
        {
            new ItemArt(CarryItem.Bun, "bun_top", "bun_side"),
            new ItemArt(CarryItem.Meat, "meat_top", "meat_side"),
            new ItemArt(CarryItem.Veggie, "veggie", "veggie"),
            new ItemArt(CarryItem.ChoppedVeggie, "veggie_chopped", "veggie_chopped"),
            new ItemArt(CarryItem.CutBun, "bun_cut_top", "bun_cut_side"),
            new ItemArt(CarryItem.CookedPatty, "patty_top", "patty_side"),
            new ItemArt(CarryItem.Burger, "burger_plate_top", "burger_plate_side"),
            new ItemArt(CarryItem.CleanPlate, "plate_top", "plate_side"),
            new ItemArt(CarryItem.DirtyPlate, "plate_dirty_top", "plate_dirty_side"),
        };

        [MenuItem("Tools/Kitchen/Setup Item Icons")]
        public static void Setup()
        {
            var sprites = new Dictionary<string, Sprite>();
            SliceAndCollect(SheetPath, SheetCells, sprites);
            SliceAndCollect(VeggiePath, VeggieCells, sprites);
            SliceAndCollect(ChoppedVeggiePath, ChoppedVeggieCells, sprites);
            AssignIconSet(sprites);
            AssetDatabase.SaveAssets();
            Debug.Log("[ItemIconArtSetup] 물건 아이콘 연결 완료");
        }

        // 그림을 칸 이름대로 자르고, 잘린 스프라이트를 이름으로 모은다. 칸 이름은 모든 그림에서 겹치지 않아야 한다.
        private static void SliceAndCollect(string path, string[][] cellNames, Dictionary<string, Sprite> sprites)
        {
            if (!SliceSheet(path, cellNames)) return;
            foreach (var sprite in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())
                sprites[sprite.name] = sprite;
        }

        private static bool SliceSheet(string path, string[][] cellNames)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError($"[ItemIconArtSetup] 그림을 찾지 못했습니다: {path}");
                return false;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            var pixels = LoadPixels(path);

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            // 이미 있는 칸은 spriteID를 유지해 다른 곳의 참조가 끊기지 않게 한다.
            var existing = provider.GetSpriteRects().ToDictionary(r => r.name);
            var rects = new List<SpriteRect>();
            int rows = cellNames.Length;
            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < cellNames[row].Length; col++)
                {
                    string name = cellNames[row][col];
                    if (name == null) continue;

                    // 텍스처 좌표는 아래에서 위로 증가하므로 위에서 센 줄 번호를 뒤집는다.
                    var cell = new RectInt(col * CellSize, (rows - 1 - row) * CellSize, CellSize, CellSize);
                    var rect = existing.TryGetValue(name, out var found) ? found : new SpriteRect { name = name, spriteID = GUID.Generate() };
                    rect.rect = OpaqueBounds(pixels, cell);
                    rect.alignment = SpriteAlignment.Center;
                    rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.border = Vector4.zero;
                    rects.Add(rect);
                }
            }
            // 이전 자동 분할 칸(Icon_HandlingFood2_0 등)은 버린다.
            provider.SetSpriteRects(rects.ToArray());

            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            names?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));

            provider.Apply();
            importer.SaveAndReimport();
            return true;
        }

        // 가져오기 설정과 상관없이 픽셀을 읽으려고 파일을 직접 연다.
        private static Texture2D LoadPixels(string path)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(File.ReadAllBytes(path));
            return texture;
        }

        // 칸 안의 그림만 감싸도록 자른다. 아이콘은 그림의 큰 변을 기준으로 크기를 맞추므로(SpotIcon, HeldItemIcon)
        // 칸 전체로 자르면 작게 그린 물건이 예전 아이콘보다 작아 보인다.
        private static Rect OpaqueBounds(Texture2D pixels, RectInt cell)
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            for (int y = cell.yMin; y < cell.yMax; y++)
            {
                for (int x = cell.xMin; x < cell.xMax; x++)
                {
                    if (pixels.GetPixel(x, y).a <= 0f) continue;
                    minX = Mathf.Min(minX, x);
                    minY = Mathf.Min(minY, y);
                    maxX = Mathf.Max(maxX, x);
                    maxY = Mathf.Max(maxY, y);
                }
            }

            if (minX > maxX) return new Rect(cell.x, cell.y, cell.width, cell.height);   // 빈 칸이면 칸 전체
            return new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
        }

        private static void AssignIconSet(Dictionary<string, Sprite> sprites)
        {
            var iconSet = AssetDatabase.LoadAssetAtPath<ItemIconSet>(IconSetPath);
            if (iconSet == null)
            {
                Debug.LogError($"[ItemIconArtSetup] ItemIconSet을 찾지 못했습니다: {IconSetPath}");
                return;
            }

            var so = new SerializedObject(iconSet);
            var entries = so.FindProperty("entries");
            foreach (var art in Items)
            {
                var entry = FindOrAddEntry(entries, art.Item);
                entry.FindPropertyRelative("sprite").objectReferenceValue = Find(sprites, art.Placed);
                entry.FindPropertyRelative("heldSprite").objectReferenceValue = Find(sprites, art.Held);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(iconSet);
        }

        private static SerializedProperty FindOrAddEntry(SerializedProperty entries, CarryItem item)
        {
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("item").intValue == (int)item) return entry;
            }

            entries.InsertArrayElementAtIndex(entries.arraySize);
            var added = entries.GetArrayElementAtIndex(entries.arraySize - 1);
            added.FindPropertyRelative("item").intValue = (int)item;
            return added;
        }

        private static Sprite Find(Dictionary<string, Sprite> sprites, string name)
        {
            if (sprites.TryGetValue(name, out var sprite)) return sprite;
            Debug.LogError($"[ItemIconArtSetup] 스프라이트 없음: {name}");
            return null;
        }
    }
}
