using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace BurgerCoop.Kitchen.EditorTools
{
    // Art/BackGround의 배치 예상도(예시.png)를 Main 씬 Tilemap으로 만든다.
    // 시안이 자주 바뀌는 단계라 다시 실행해도 같은 결과가 나오도록 기존 Grid를 지우고 새로 만든다.
    public static class KitchenTilemapBuilder
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string SpriteFolder = "Assets/Art/BackGround";
        private const string TileFolder = "Assets/Art/BackGround/Tiles";

        // 32px 타일을 3배로 그리면 한 칸이 96px이다. 1080 / 96 / 2 = 5.625
        private const float CameraSize = 5.625f;
        private static readonly Vector3 GridOrigin = new Vector3(-9.5f, -5.625f, 0f);

        private const int FloorSortingOrder = -20;
        private const int FirstCounterSortingOrder = -19; // 11줄이어도 플레이어(5~6)보다 뒤에 그려진다
        private const char FloorCode = '.';
        private const string FloorSprite = "floor";
        private const string WallSprite = "tile_wall_basic";

        // 화면 위에서 아래 순서. 기획 예시는 9줄이고, 16:9를 채우려고 바닥 줄을 추가했다.
        // 맨 윗줄은 빈 벽 줄이다. 조리대가 화면 위 끝에 붙으면 그 위에 뜨는 아이콘이 잘리기 때문이다.
        private static readonly string[] Layout =
        {
            "WWWWWWWWWWWWWWWWWWW",
            "WcWCCWSsWWWWWGGWTTW",
            "W........W........A",
            "W........p........A",
            "t........i........W",
            "u........n........V",
            "l........d........V",
            "l........W........W",   // 야채 창고 2칸 모두 양상추 그림 (치즈 재료는 없다)
            "W........W........r",
            "x.................W",
            "WWWWWWWWWWWWWWWWWWW",
        };

        private static readonly Dictionary<char, string> SpriteByCode = new Dictionary<char, string>
        {
            { 'W', WallSprite },
            { 'C', "tile_cut_1" },
            { 'c', "tile_cut_bun" },
            // 이름 끝이 " 1"인 그림은 2026-12-02에 다시 그린 타일이다. 이전 그림은 비교용으로 폴더에 남아 있다
            { 'S', "tile_sink1 1" },
            { 's', "tile_sink2 1" },
            { 'G', "tile_grill 1" },
            { 'T', "tile_stack 1" },
            { 'A', "tile_sauce 1" },
            { 'V', "tile_serve" },
            // 가운데 기둥 전달대. 재료 두 칸(p, i)과 접시 두 칸(n, d)이 각각 같은 그림을 쓴다
            { 'p', "tile_pass 1" },
            { 'i', "tile_pass 1" },
            { 'n', "tile_plates 1" },
            { 'd', "tile_plates 1" },
            // 접시 반환구 (PlateReturn). tile_plates_return은 그림에 접시가 있어 위에 뜨는 접시 아이콘과 겹쳐 보여, 위가 빈 접시 전달대 그림을 쓴다
            { 'r', "tile_plates 1" },
            { 't', "tile_tomato 1" },
            { 'b', "tile_beef 1" },
            { 'u', "tile_bun 1" },
            { 'l', "tile_lettuce 1" },
            { 'e', "tile_cheese 1" },
            { 'x', "tile_trashbin" },
        };

        // 여러 칸짜리 조리대는 가운데에 둔다. 상호작용 거리를 스테이션 위치에서 재기 때문이다.
        private static readonly Dictionary<string, Vector2> StationPositions = new Dictionary<string, Vector2>
        {
            { "Station_Prep", new Vector2(-5.5f, 3.875f) },
            { "Station_Dish", new Vector2(-2.5f, 3.875f) },
            { "Station_Bun", new Vector2(-8f, 3.875f) },
            { "Station_Patty", new Vector2(4.5f, 3.875f) },
            { "Station_Stack", new Vector2(7.5f, 3.875f) },
            { "Station_Serve", new Vector2(9f, -0.625f) },
            // 왼쪽 벽 창고 칸 중심 (위에서부터 4~7번 줄). 타일 그림과 상관없이 아이콘으로 무엇을 꺼내는지 보여준다
            { "Storage_Meat", new Vector2(-9f, 0.875f) },
            { "Storage_Bun", new Vector2(-9f, -0.125f) },
            { "Storage_Veggie_1", new Vector2(-9f, -1.125f) },
            { "Storage_Veggie_2", new Vector2(-9f, -2.125f) },
            // 가운데 기둥 전달대 두 칸(p, i 칸 중심)과 쌓기대(쌓기 조리대 가운데)
            { "Pass_0", new Vector2(0f, 1.875f) },
            { "Pass_1", new Vector2(0f, 0.875f) },
            { "StackTray", new Vector2(7.5f, 3.875f) },
            { "PlateReturn", new Vector2(9f, -3.125f) },
            // 재료 전달대 아래 접시 전달대 (n: 깨끗한 접시, d: 더러운 접시)
            { "PlatePass_Clean", new Vector2(0f, -0.125f) },
            { "PlatePass_Dirty", new Vector2(0f, -1.125f) },
        };

        // 원래 위치(0, 0)는 가운데 기둥 안이다.
        private static readonly Vector3 PlayerStart = new Vector3(-4f, 0f, 0f);

        private static int RowCount => Layout.Length;
        private static int ColumnCount => Layout[0].Length;

        [MenuItem("Tools/Kitchen/Build Tilemap")]
        public static void Build()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var world = GameObject.Find("World");
            if (world == null)
            {
                Debug.LogError("[KitchenTilemapBuilder] World 오브젝트를 찾지 못했습니다.");
                return;
            }

            RemoveOldWorld(world.transform);
            BuildTilemaps(world.transform);
            MoveStations();
            MovePlayer();
            SetupCamera();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[KitchenTilemapBuilder] 주방 Tilemap 생성 완료");
        }

        private static void RemoveOldWorld(Transform world)
        {
            string[] names = { "Grid", "Floor", "Wall_Top", "Wall_Bottom", "Wall_Left", "Wall_Right" };
            foreach (string childName in names)
            {
                Transform child = world.Find(childName);
                if (child != null) Object.DestroyImmediate(child.gameObject);
            }
        }

        private static void BuildTilemaps(Transform world)
        {
            var gridObject = new GameObject("Grid", typeof(Grid));
            gridObject.transform.SetParent(world, false);
            gridObject.transform.localPosition = GridOrigin;

            Tilemap floor = CreateRenderedTilemap(gridObject.transform, "Tilemap_Floor", FloorSortingOrder);
            Tilemap collision = CreateCollisionTilemap(gridObject.transform);

            TileBase floorTile = GetOrCreateTile(FloorSprite, Tile.ColliderType.None);
            TileBase wallTile = GetOrCreateTile(WallSprite, Tile.ColliderType.Grid);

            for (int row = 0; row < RowCount; row++)
            {
                // 타일이 칸보다 위로 돌출되어 아랫줄이 윗줄의 앞면을 덮어야 한다.
                // 한 Tilemap의 Individual 정렬에서는 벽 타일이 항상 다른 타일 아래에 그려져, 줄마다 나눠 순서를 고정한다.
                Tilemap counters = CreateRenderedTilemap(
                    gridObject.transform, $"Tilemap_Counters_{row:00}", FirstCounterSortingOrder + row);

                // Tilemap의 y는 위로 증가하므로 위에서부터 센 줄 번호를 뒤집는다.
                int y = RowCount - 1 - row;

                // 19칸은 1920px에 96px가 모자라, 양옆에 벽을 한 칸씩 두고 반 칸만 보이게 한다.
                PlaceCounter(counters, collision, new Vector3Int(-1, y, 0), wallTile);
                PlaceCounter(counters, collision, new Vector3Int(ColumnCount, y, 0), wallTile);

                for (int col = 0; col < ColumnCount; col++)
                {
                    var cell = new Vector3Int(col, y, 0);
                    char code = Layout[row][col];
                    if (code == FloorCode)
                        floor.SetTile(cell, floorTile);
                    else
                        PlaceCounter(counters, collision, cell, GetOrCreateTile(SpriteByCode[code], Tile.ColliderType.Grid));
                }
            }

            BakeCollision(collision);
        }

        // 충돌체를 타일보다 먼저 붙여서, 타일을 다 깐 뒤 합친 모양을 다시 만들어야 한다.
        // 하지 않으면 빈 모양이 씬에 저장되어 플레이어가 벽을 통과한다.
        private static void BakeCollision(Tilemap collision)
        {
            collision.GetComponent<TilemapCollider2D>().ProcessTilemapChanges();
            collision.GetComponent<CompositeCollider2D>().GenerateGeometry();
        }

        private static void PlaceCounter(Tilemap counters, Tilemap collision, Vector3Int cell, TileBase tile)
        {
            counters.SetTile(cell, tile);
            collision.SetTile(cell, tile);
        }

        private static Tilemap CreateRenderedTilemap(Transform grid, string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(grid, false);
            var tilemap = go.GetComponent<Tilemap>();
            tilemap.tileAnchor = Vector3.zero;
            go.GetComponent<TilemapRenderer>().sortingOrder = sortingOrder;
            return tilemap;
        }

        // 그림은 줄별 Tilemap이 맡고, 충돌은 이 Tilemap 하나로 모은다.
        private static Tilemap CreateCollisionTilemap(Transform grid)
        {
            var go = new GameObject("Tilemap_Collision", typeof(Tilemap));
            go.transform.SetParent(grid, false);
            var tilemap = go.GetComponent<Tilemap>();
            tilemap.tileAnchor = Vector3.zero;

            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;

            // 칸 경계에 플레이어가 걸리지 않도록 충돌체를 하나로 합친다.
            var tileCollider = go.AddComponent<TilemapCollider2D>();
            tileCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
            var composite = go.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            return tilemap;
        }

        private static Tile GetOrCreateTile(string spriteName, Tile.ColliderType colliderType)
        {
            string tilePath = $"{TileFolder}/{spriteName}.asset";
            var tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
            if (tile == null)
            {
                if (!AssetDatabase.IsValidFolder(TileFolder))
                    AssetDatabase.CreateFolder(SpriteFolder, "Tiles");
                tile = ScriptableObject.CreateInstance<Tile>();
                AssetDatabase.CreateAsset(tile, tilePath);
            }

            tile.sprite = LoadSprite(spriteName);
            tile.colliderType = colliderType;
            EditorUtility.SetDirty(tile);
            return tile;
        }

        private static Sprite LoadSprite(string spriteName)
        {
            string path = $"{SpriteFolder}/{spriteName}.png";
            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
            if (sprite == null) Debug.LogError($"[KitchenTilemapBuilder] 스프라이트 없음: {path}");
            return sprite;
        }

        private static void MoveStations()
        {
            foreach (var pair in StationPositions)
            {
                var station = GameObject.Find(pair.Key);
                if (station == null)
                {
                    Debug.LogError($"[KitchenTilemapBuilder] 스테이션 없음: {pair.Key}");
                    continue;
                }

                station.transform.position = pair.Value;

                // 충돌과 그림은 이제 타일이 맡는다.
                // 창고에는 Body, Label이 없다
                HideChild(station.transform, "Body");
                HideChild(station.transform, "Label");
            }
        }

        private static void HideChild(Transform parent, string childName)
        {
            Transform child = parent.Find(childName);
            if (child != null) child.gameObject.SetActive(false);
        }

        private static void MovePlayer()
        {
            var player = GameObject.Find("Player");
            if (player != null) player.transform.position = PlayerStart;
            else Debug.LogError("[KitchenTilemapBuilder] Player 오브젝트를 찾지 못했습니다.");
        }

        private static void SetupCamera()
        {
            var camera = GameObject.Find("Main Camera")?.GetComponent<Camera>();
            if (camera == null)
            {
                Debug.LogError("[KitchenTilemapBuilder] Main Camera를 찾지 못했습니다.");
                return;
            }

            camera.orthographicSize = CameraSize;
            camera.allowMSAA = false; // 픽셀 경계가 번지는 것을 막는다
        }
    }
}
