using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Slimes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Laboratory.Tests
{
    /// <summary>Checks that the laboratory stays playable when somebody moves walls or furniture.</summary>
    public sealed class LaboratorySceneTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Laboratory.unity";

        // A person: a little wider and taller than the demo player, so nobody gets stuck.
        private const float PlayerRadius = 0.35f;
        private const float PlayerHeight = 1.8f;
        private const float StepHeight = 0.3f;
        private const float CellSize = 0.25f;
        private const float OutsideCellSize = 0.5f;
        private const float ArmLength = 1.5f;

        // The walls of the start area, seen from above.
        private static readonly Rect StartArea = Rect.MinMaxRect(-16f, -6f, 16f, 6f);

        private Scene _scene;

        /// <summary>Opens the laboratory next to the scene of the test runner.</summary>
        [OneTimeSetUp]
        public void OpenScene()
        {
            _scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            // Player and slimes move, so they block no way.
            foreach (GameObject root in _scene.GetRootGameObjects().Where(root => root.name == "Player" || root.name == "SlimeWorld"))
            {
                foreach (Collider part in root.GetComponentsInChildren<Collider>())
                {
                    part.enabled = false;
                }
            }

            Physics.SyncTransforms();
        }

        /// <summary>Closes the laboratory without saving.</summary>
        [OneTimeTearDown]
        public void CloseScene()
        {
            EditorSceneManager.CloseScene(_scene, true);
        }

        /// <summary>A deleted prefab, mesh, material or script leaves a hole that is easily overlooked.</summary>
        [Test]
        public void NothingIsMissing()
        {
            foreach (Transform part in All<Transform>())
            {
                Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(part.gameObject), Is.Zero, part.name);
                Assert.That(PrefabUtility.IsPrefabAssetMissing(part.gameObject), Is.False, part.name);
            }

            foreach (MeshFilter filter in All<MeshFilter>())
            {
                Assert.That(filter.sharedMesh, Is.Not.Null, filter.name);
                Assert.That(filter.GetComponent<MeshRenderer>().sharedMaterials, Has.None.Null, filter.name);
            }
        }

        /// <summary>A normal without a direction becomes an invalid pixel, which the glow effect blows up to a white ball.</summary>
        [Test]
        public void EveryMeshHasValidNormals()
        {
            foreach (Mesh mesh in All<MeshFilter>().Select(filter => filter.sharedMesh).Distinct())
            {
                Vector3[] normals = mesh.normals;
                Assert.That(mesh.triangles.Count(corner => !(normals[corner].sqrMagnitude > 0.5f)), Is.Zero, mesh.name);
            }
        }

        /// <summary>Slimes need exactly one world, and every floor has to show their puddles.</summary>
        [Test]
        public void SlimesLeaveMarksOnEveryFloor()
        {
            Assert.That(All<SlimeWorld>().Count(), Is.EqualTo(1));
            SlimeFilm film = All<SlimeFilm>().Single();
            List<Collider> floors = All<Collider>().Where(part => part.name.StartsWith("Floor_")).ToList();
            Assert.That(floors, Is.Not.Empty);
            foreach (Collider floor in floors)
            {
                Assert.That(film.Holds(floor), Is.True, floor.name);
            }
        }

        /// <summary>The player can walk up to every place of the game, but not leave the start area.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void EveryPlaceCanBeReachedOnFoot(bool repaired)
        {
            ShowRepaired(repaired);
            Transform places = All<Transform>().Single(part => part.name == "Places");
            Vector3 spawn = places.Find("PlayerSpawn").position;
            HashSet<Vector2Int> reached = Walk(spawn);

            foreach (Vector2Int cell in reached)
            {
                Assert.That(StartArea.Contains(new Vector2(cell.x, cell.y) * CellSize), Is.True, $"the player escapes at {cell.x * CellSize}, {cell.y * CellSize}");
            }

            foreach (Transform place in places)
            {
                var target = new Vector2(place.position.x, place.position.z);
                float nearest = reached.Min(cell => Vector2.Distance(new Vector2(cell.x, cell.y) * CellSize, target));
                Assert.That(nearest, Is.LessThan(ArmLength), place.name);
            }

            ShowRepaired(false);
        }

        /// <summary>The dirt on the walls runs on from one wall to the next instead of starting anew at every joint.</summary>
        [Test]
        public void WallPatternRunsAcrossTheJoints()
        {
            List<MeshRenderer> walls = All<MeshRenderer>().Where(part => part.name.StartsWith("Wall_") && part.sharedMaterials.Any(IsPlaster)).ToList();
            Assert.That(walls.Count, Is.GreaterThan(30));
            foreach (MeshRenderer wall in walls)
            {
                // The pattern follows local x, so the offset has to make up for the place of the wall.
                float along = Vector3.Dot(wall.transform.position, wall.transform.right);
                foreach (Material material in wall.sharedMaterials.Where(IsPlaster))
                {
                    float expected = along * material.mainTextureScale.x;
                    float gap = Mathf.Repeat(expected - material.mainTextureOffset.x + 0.5f, 1f) - 0.5f;
                    Assert.That(gap, Is.EqualTo(0f).Within(0.001f), $"{wall.name} at {wall.transform.position}");
                }
            }
        }

        /// <summary>True for the painted surfaces of a wall, whatever step of the pattern they show.</summary>
        private static bool IsPlaster(Material material)
        {
            return material.name.StartsWith("Lab_WallUpper") || material.name.StartsWith("Lab_WallLower");
        }

        /// <summary>A cobweb needs hold on several sides. In the air it looks like an umbrella.</summary>
        [Test]
        public void CobwebsAreHeldByTheirSurroundings()
        {
            List<MeshFilter> webs = All<MeshFilter>().Where(part => part.name == "Cobweb").ToList();
            Assert.That(webs.Count, Is.GreaterThan(20));
            foreach (MeshFilter web in webs)
            {
                Vector3[] points = web.sharedMesh.vertices;
                Vector2[] places = web.sharedMesh.uv;
                // Frames and posts have no collider of their own, the wall behind them is a little further away.
                int held = Enumerable.Range(0, points.Length / 2).Where(i => places[i].y > 0.999f)
                    .Count(i => Physics.CheckSphere(web.transform.TransformPoint(points[i]), 0.17f));
                Assert.That(held, Is.GreaterThanOrEqualTo(4), $"{web.sharedMesh.name} at {web.transform.position}");
            }
        }

        /// <summary>Rocks and furniture are solid exactly where they can be seen.</summary>
        [TestCase("Rock_A")]
        [TestCase("Rock_B")]
        [TestCase("Log")]
        [TestCase("Bench")]
        [TestCase("Shelf_A")]
        [TestCase("Workbench")]
        public void BodiesFollowTheVisibleSurface(string prefab)
        {
            var thing = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Laboratory/{prefab}.prefab");
            Collider[] bodies = thing.GetComponents<Collider>();
            Assert.That(bodies.Length, Is.EqualTo(1));
            var body = bodies[0] as MeshCollider;
            Assert.That(body, Is.Not.Null);
            Bounds look = thing.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.That((body.sharedMesh.bounds.center - look.center).magnitude, Is.LessThan(0.05f));
            Assert.That((body.sharedMesh.bounds.size - look.size).magnitude, Is.LessThan(0.05f));
        }

        /// <summary>Every repair needs both states, and the game starts with the broken one.</summary>
        [Test]
        public void EveryRepairStartsBroken()
        {
            List<Transform> repairs = Repairs();
            Assert.That(repairs, Is.Not.Empty);
            foreach (Transform repair in repairs)
            {
                Assert.That(repair.childCount, Is.EqualTo(2), repair.name);
                Assert.That(repair.Find("Broken").gameObject.activeSelf, Is.True, repair.name);
                Assert.That(repair.Find("Repaired").gameObject.activeSelf, Is.False, repair.name);
            }
        }

        /// <summary>The object of every repair.</summary>
        private List<Transform> Repairs()
        {
            return All<Transform>().Single(part => part.name == "Repairs").Cast<Transform>().ToList();
        }

        /// <summary>Switches all repairs at once, as if the player had finished the demo.</summary>
        private void ShowRepaired(bool repaired)
        {
            foreach (Transform repair in Repairs())
            {
                repair.Find("Broken").gameObject.SetActive(!repaired);
                repair.Find("Repaired").gameObject.SetActive(repaired);
            }

            Physics.SyncTransforms();
        }

        /// <summary>
        /// Outside is finished, only the door is barred. Once it is open, one can walk as far as the cave and never fall
        /// out of the world.
        /// </summary>
        [Test]
        public void OpeningTheDoorLeadsToTheCave()
        {
            Transform door = All<Transform>().Single(part => part.name == "Wall_Entrance_Barred");
            var barriers = new[] { "Planks", "Leaf_Left", "Leaf_Right" }.Select(part => door.Find(part).gameObject).ToList();
            Vector3 spawn = All<Transform>().Single(part => part.name == "PlayerSpawn").position;
            Vector3 cave = All<Transform>().Single(part => part.name == "Cave_Entrance").position;
            try
            {
                barriers.ForEach(barrier => barrier.SetActive(false));
                Physics.SyncTransforms();
                Dictionary<Vector2Int, float> reached = WalkOutside(spawn);
                float nearest = reached.Min(cell => Vector2.Distance(new Vector2(cell.Key.x, cell.Key.y) * OutsideCellSize, new Vector2(cave.x, cave.z)));
                Assert.That(nearest, Is.LessThan(4f), "the cave is out of reach");
                Assert.That(reached.Values.Min(), Is.GreaterThan(-1f), "the player falls out of the world");
            }
            finally
            {
                barriers.ForEach(barrier => barrier.SetActive(true));
                Physics.SyncTransforms();
            }
        }

        /// <summary>The ground for belts, machines and storage stays empty, also above and below the yards. Only furniture added later by the player belongs there.</summary>
        [Test]
        public void BuildAreasAreEmpty()
        {
            foreach (BoxCollider area in BuildAreas())
            {
                Vector3 half = area.size * 0.5f - Vector3.one * 0.05f;
                Collider[] inside = Physics.OverlapBox(area.transform.TransformPoint(area.center), half, area.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
                Assert.That(inside.Select(part => part.name), Is.Empty, area.name);
            }
        }

        /// <summary>Once the doors are open, belts, slimes and players get from the mine through the yards into the factory.</summary>
        [TestCase("Wall_Gate_02", "FactoryWest", "FactoryEast")]
        [TestCase("Wall_Entrance_Barred Freight_Gate_West Freight_Gate_East", "MineYard", "FreightYard", "FactoryWest", "FactoryEast", "EastYard")]
        public void OpenDoorsLeadToTheBuildAreas(string doors, params string[] areas)
        {
            string[] names = doors.Split(' ');
            var barriers = All<Transform>().Where(part => names.Contains(part.name))
                .SelectMany(door => door.Cast<Transform>()).Where(part => part.name == "Planks" || part.name.StartsWith("Leaf_")).Select(part => part.gameObject).ToList();
            Assert.That(barriers, Has.Count.GreaterThanOrEqualTo(names.Length * 2));
            Vector3 spawn = All<Transform>().Single(part => part.name == "PlayerSpawn").position;
            try
            {
                barriers.ForEach(barrier => barrier.SetActive(false));
                Physics.SyncTransforms();
                Dictionary<Vector2Int, float> reached = WalkOutside(spawn);
                foreach (string name in areas)
                {
                    Vector3 center = BuildAreas().Single(area => area.name == name).transform.position;
                    var cell = new Vector2Int(Mathf.RoundToInt(center.x / OutsideCellSize), Mathf.RoundToInt(center.z / OutsideCellSize));
                    Assert.That(reached.ContainsKey(cell), Is.True, name + " is out of reach");
                    Assert.That(reached[cell], Is.EqualTo(center.y).Within(0.1f), name);
                }
            }
            finally
            {
                barriers.ForEach(barrier => barrier.SetActive(true));
                Physics.SyncTransforms();
            }
        }

        /// <summary>Nobody gets out of the valley, neither on foot nor by jumping or flying over the mountains.</summary>
        [Test]
        public void TheValleyIsClosedOnAllSides()
        {
            Transform border = All<Transform>().Single(part => part.name == "WorldBorder");
            foreach (Vector3 start in new[] { Vector3.up * 30f, new Vector3(-100f, 40f, -95f), new Vector3(100f, 40f, 115f) })
            {
                for (var i = 0; i < 2000; i++)
                {
                    // Evenly spread over all directions.
                    float y = 1f - 2f * (i + 0.5f) / 2000f;
                    var direction = new Vector3(Mathf.Cos(i * 2.4f) * Mathf.Sqrt(1f - y * y), y, Mathf.Sin(i * 2.4f) * Mathf.Sqrt(1f - y * y));
                    Assert.That(Physics.RaycastAll(start, direction, 400f).Any(hit => hit.transform == border), Is.True, $"gap from {start} towards {direction}");
                }
            }

            // The barrier stands in front of the mountains, so nobody can climb them.
            List<Bounds> walls = border.GetComponents<BoxCollider>().Select(wall => wall.bounds).ToList();
            foreach (Transform cliff in All<Transform>().Where(part => part.name == "Cliff"))
            {
                Assert.That(walls.Any(wall => wall.Contains(new Vector3(cliff.position.x, 0f, cliff.position.z))), Is.True, $"cliff at {cliff.position}");
            }
        }

        /// <summary>The marked building grounds. Their colliders are switched off and only store the size.</summary>
        private List<BoxCollider> BuildAreas()
        {
            List<BoxCollider> areas = All<Transform>().Single(part => part.name == "BuildAreas").GetComponentsInChildren<BoxCollider>(true).ToList();
            Assert.That(areas, Is.Not.Empty);
            return areas;
        }

        /// <summary>Like <see cref="Walk"/>, but follows hills and steps. Returns the height of the ground in every cell.</summary>
        private static Dictionary<Vector2Int, float> WalkOutside(Vector3 start)
        {
            var first = new Vector2Int(Mathf.RoundToInt(start.x / OutsideCellSize), Mathf.RoundToInt(start.z / OutsideCellSize));
            var reached = new Dictionary<Vector2Int, float> { { first, start.y } };
            var open = new Queue<Vector2Int>(reached.Keys);
            Vector2Int[] steps = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            while (open.Count > 0)
            {
                Vector2Int cell = open.Dequeue();
                float height = reached[cell];
                foreach (Vector2Int step in steps)
                {
                    Vector2Int next = cell + step;
                    if (reached.ContainsKey(next))
                    {
                        continue;
                    }

                    var above = new Vector3(next.x * OutsideCellSize, height + 1f, next.y * OutsideCellSize);
                    Assert.That(Physics.Raycast(above, Vector3.down, out RaycastHit ground, 10f, ~0, QueryTriggerInteraction.Ignore), Is.True, $"no ground at {above}");
                    Vector3 foot = ground.point + Vector3.up * (StepHeight + PlayerRadius);
                    Vector3 head = ground.point + Vector3.up * (PlayerHeight - PlayerRadius);
                    // One cell may rise as far as a slope of 45 degrees.
                    if (Mathf.Abs(ground.point.y - height) <= OutsideCellSize && !Physics.CheckCapsule(foot, head, PlayerRadius, ~0, QueryTriggerInteraction.Ignore))
                    {
                        reached.Add(next, ground.point.y);
                        open.Enqueue(next);
                    }
                }
            }

            return reached;
        }

        /// <summary>Spreads out from the start, cell by cell, over all free floor.</summary>
        private static HashSet<Vector2Int> Walk(Vector3 start)
        {
            var first = new Vector2Int(Mathf.RoundToInt(start.x / CellSize), Mathf.RoundToInt(start.z / CellSize));
            Assert.That(IsFree(first), Is.True, "something stands on the spawn point");
            var reached = new HashSet<Vector2Int> { first };
            var open = new Queue<Vector2Int>(reached);
            Vector2Int[] steps = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            while (open.Count > 0)
            {
                Vector2Int cell = open.Dequeue();
                // Outside of the walls there is no need to go on.
                if (!StartArea.Contains(new Vector2(cell.x, cell.y) * CellSize))
                {
                    continue;
                }

                foreach (Vector2Int step in steps)
                {
                    Vector2Int next = cell + step;
                    if (!reached.Contains(next) && IsFree(next))
                    {
                        reached.Add(next);
                        open.Enqueue(next);
                    }
                }
            }

            return reached;
        }

        /// <summary>Whether a person fits here. Anything lower than a step is ignored.</summary>
        private static bool IsFree(Vector2Int cell)
        {
            var foot = new Vector3(cell.x * CellSize, StepHeight + PlayerRadius, cell.y * CellSize);
            Vector3 head = foot + Vector3.up * (PlayerHeight - StepHeight - PlayerRadius * 2f);
            return !Physics.CheckCapsule(foot, head, PlayerRadius, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>All components of one kind in the laboratory, including inactive ones.</summary>
        private IEnumerable<T> All<T>() where T : Component
        {
            return _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));
        }
    }
}
