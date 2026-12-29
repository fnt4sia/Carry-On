using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarryOn.EditorTools
{
    /// <summary>
    /// Checks the things that are easy to forget when authoring a level: missing config,
    /// orders for items the level never spawns, a gate nothing can enter, zeroed belt
    /// speeds, and conveyor seam rules (same uniform scale, same deck height where belts touch).
    ///
    /// Menu: Carry On > Validate Open Scene / Validate All Build Scenes.
    /// Findings are logged with the offending object as context, so clicking the log
    /// selects it in the hierarchy.
    /// </summary>
    public static class LevelValidator
    {
        private const float HeightTolerance = 0.01f;
        private const string BeltSurfaceMaterialName = "BeltSurface";
        private const string BeltShaderName = "Shader Graphs/ConveyorBelt";
        private const string BeltAxisProperty = "_BeltAxis";

        private class Report
        {
            public readonly List<string> Errors = new();
            public readonly List<string> Warnings = new();

            public void Error(string message, Object context)
            {
                Errors.Add(message);
                Debug.LogError($"[LevelValidator] {message}", context);
            }

            public void Warn(string message, Object context)
            {
                Warnings.Add(message);
                Debug.LogWarning($"[LevelValidator] {message}", context);
            }
        }

        [MenuItem("Carry On/Validate Open Scene %#v")]
        public static void ValidateOpenScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            Report report = new();
            Validate(scene, report);
            Summarize(scene.name, report);
        }

        [MenuItem("Carry On/Validate All Build Scenes")]
        public static void ValidateAllBuildScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string activeScenePath = SceneManager.GetActiveScene().path;
            Report report = new();

            foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
            {
                if (!buildScene.enabled)
                    continue;

                Scene scene = EditorSceneManager.OpenScene(buildScene.path, OpenSceneMode.Single);
                Validate(scene, report);
            }

            if (!string.IsNullOrEmpty(activeScenePath))
                EditorSceneManager.OpenScene(activeScenePath, OpenSceneMode.Single);

            Summarize("all build scenes", report);
        }

        private static void Summarize(string label, Report report)
        {
            if (report.Errors.Count == 0 && report.Warnings.Count == 0)
                Debug.Log($"[LevelValidator] {label}: OK — no problems found.");
            else
                Debug.Log($"[LevelValidator] {label}: {report.Errors.Count} error(s), {report.Warnings.Count} warning(s). See entries above.");
        }

        private static void Validate(Scene scene, Report report)
        {
            // Only gameplay scenes have a level to validate.
            LevelContext context = FindInScene<LevelContext>(scene).FirstOrDefault();
            if (context == null)
            {
                // A menu scene has no level rules to check, but it can still carry belts — and a
                // belt whose stripes scroll the wrong way under the luggage looks broken anywhere.
                foreach (Conveyor conveyor in FindInScene<Conveyor>(scene))
                    ValidateBeltStripes(conveyor, report);

                return;
            }

            LevelConfig config = ReadObject<LevelConfig>(context, "levelConfig");

            ValidateContext(scene, context, config, report);
            ValidateRequiredSystems(scene, report);
            ValidateLuggagePool(scene, config, report);
            ValidateStations(scene, report);
            ValidateConveyors(scene, report);
            ValidateGates(scene, report);
            ValidateOrderMachines(scene, config, report);
        }

        private static void ValidateContext(Scene scene, LevelContext context, LevelConfig config, Report report)
        {
            if (FindInScene<LevelContext>(scene).Count > 1)
                report.Error($"{scene.name}: more than one LevelContext in the scene.", context);

            if (config == null)
            {
                report.Error($"{scene.name}: LevelContext has no LevelConfig assigned.", context);
                return;
            }

            if (!string.IsNullOrWhiteSpace(config.sceneName) && config.sceneName != scene.name)
            {
                report.Error(
                    $"{scene.name}: LevelContext uses '{config.name}', whose sceneName is '{config.sceneName}'. " +
                    "The config is pointing at a different scene.", context);
            }

            if (config.luggagePrefabs == null || config.luggagePrefabs.Count == 0)
                report.Error($"{scene.name}: '{config.name}' has no luggagePrefabs — nothing will ever spawn.", config);
        }

        private static void ValidateRequiredSystems(Scene scene, Report report)
        {
            RequireOne<GameManager>(scene, report);
            RequireOne<LuggageSpawner>(scene, report);
            RequireOne<LuggageSink>(scene, report);

            PlayerSpawner spawner = FindInScene<PlayerSpawner>(scene).FirstOrDefault();
            if (spawner == null)
            {
                report.Error($"{scene.name}: no PlayerSpawner — players would stay wherever they were left.", null);
                return;
            }

            SerializedProperty points = new SerializedObject(spawner).FindProperty("spawnPoints");
            if (points == null || points.arraySize == 0)
                report.Error($"{scene.name}: PlayerSpawner has no spawn points assigned.", spawner);
        }

        private static void RequireOne<T>(Scene scene, Report report) where T : Component
        {
            if (FindInScene<T>(scene).Count == 0)
                report.Error($"{scene.name}: no {typeof(T).Name} in the scene.", null);
        }

        private static void ValidateLuggagePool(Scene scene, LevelConfig config, Report report)
        {
            if (config == null || config.luggagePrefabs == null)
                return;

            foreach (GameObject prefab in config.luggagePrefabs)
            {
                if (prefab == null)
                {
                    report.Error($"{scene.name}: '{config.name}' has an empty slot in luggagePrefabs.", config);
                    continue;
                }

                if (prefab.GetComponent<Luggage>() == null)
                    report.Error($"{scene.name}: luggage prefab '{prefab.name}' has no Luggage component.", config);
            }

            // Every item an order can ask for has to come off the belt, or that order can never be filled.
            HashSet<ItemType> spawnable = new(config.luggagePrefabs
                .Where(prefab => prefab != null && prefab.GetComponent<Luggage>() != null)
                .Select(prefab => prefab.GetComponent<Luggage>().type));

            if (config.orderItems == null || config.orderItems.Count == 0)
                report.Error($"{scene.name}: '{config.name}' has no orderItems — no order can ever be made.", config);
            else
                foreach (ItemType item in config.orderItems.Distinct())
                    if (!spawnable.Contains(item))
                        report.Error($"{scene.name}: '{config.name}' orders {item}, but no luggagePrefabs entry is a {item}.", config);
        }

        /// <summary>
        /// Seam rules. Belts only line up if mating pieces share a uniform scale and sit at
        /// the same deck height; otherwise luggage steps, snags, or drops at the join.
        /// </summary>
        private static void ValidateConveyors(Scene scene, Report report)
        {
            List<Conveyor> conveyors = FindInScene<Conveyor>(scene);
            if (conveyors.Count == 0)
                return;

            foreach (Conveyor conveyor in conveyors)
            {
                SerializedObject so = new(conveyor);

                // Belt speed lives on the prefab now, so the failure to catch is a zeroed
                // value rather than an unassigned asset.
                if (so.FindProperty("moveSpeed")?.floatValue <= 0f)
                    report.Error($"{conveyor.name}: moveSpeed is 0 — the belt will not move luggage.", conveyor);

                // Turn pieces steer around a pivot; without it they fall back to straight.
                bool isTurn = so.FindProperty("shape")?.enumValueIndex == 1;
                if (isTurn && so.FindProperty("turnPivot")?.objectReferenceValue == null)
                    report.Error($"{conveyor.name}: Turn shape but no turnPivot — it will steer straight through the corner.", conveyor);

                // A straight may be stretched along its own X or Z: what mates with the next piece is
                // its deck height, checked below. A turn must stay uniform, or the arc it steers
                // along no longer fits its mesh.
                Vector3 scale = conveyor.transform.lossyScale;
                bool uniform = Approximately(scale.x, scale.y) && Approximately(scale.y, scale.z);
                if (isTurn && !uniform)
                {
                    report.Error(
                        $"{conveyor.name}: non-uniform scale {Format(scale)}. A turn must be uniformly scaled or the arc it " +
                        "steers along will not fit its mesh.", conveyor);
                }

                if (!HasBeltSurfaceMaterial(conveyor))
                {
                    report.Warn(
                        $"{conveyor.name}: deck collider has no '{BeltSurfaceMaterialName}' physic material. " +
                        "Friction will fight the belt's velocity steering.", conveyor);
                }

                ValidateBeltStripes(conveyor, report);
            }

            // The deck is level with the piece's pivot. Pieces that touch must agree or the seam steps and
            // luggage catches on the lip. Separate belts may run at different heights.
            for (int i = 0; i < conveyors.Count; i++)
            {
                for (int j = i + 1; j < conveyors.Count; j++)
                {
                    float step = Mathf.Abs(conveyors[i].transform.position.y - conveyors[j].transform.position.y);
                    if (step < 0.005f || !TouchesFromAbove(conveyors[i], conveyors[j]))
                        continue;

                    report.Warn(
                        $"{conveyors[i].name} and {conveyors[j].name} touch, but their decks are {step:0.00} m apart in " +
                        "height. Connected belts must share one height or the seam will step.", conveyors[i]);
                }
            }
        }

        private static bool TouchesFromAbove(Conveyor a, Conveyor b)
        {
            MeshRenderer meshA = a.GetComponentInChildren<MeshRenderer>();
            MeshRenderer meshB = b.GetComponentInChildren<MeshRenderer>();
            if (meshA == null || meshB == null)
                return false;

            Bounds boundsA = meshA.bounds;
            boundsA.Expand(new Vector3(0.1f, float.MaxValue, 0.1f));
            return boundsA.Intersects(meshB.bounds);
        }

        /// <summary>
        /// The belt's stripes scroll along a world-space axis stored on the material, while the
        /// luggage travels along the piece's own forward. Nothing links the two, so rotating a
        /// piece without swapping its material leaves the stripes crawling sideways or backwards
        /// under the bags. This is the check that catches it.
        /// </summary>
        private static void ValidateBeltStripes(Conveyor conveyor, Report report)
        {
            Material belt = null;
            foreach (Renderer renderer in conveyor.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material != null && material.shader != null && material.shader.name == BeltShaderName)
                        belt = material;
                }
            }

            if (belt == null)
            {
                report.Warn(
                    $"{conveyor.name}: no '{BeltShaderName}' material anywhere on the piece, so its deck renders " +
                    "static while the belt still carries luggage. The belt material goes on the 'Model' child, " +
                    "not on the conveyor root.", conveyor);
                return;
            }

            if (!belt.HasProperty(BeltAxisProperty))
                return;

            Vector3 axis = belt.GetVector(BeltAxisProperty);
            Vector3 forward = conveyor.transform.forward;
            if (Vector3.Dot(axis.normalized, forward) < 0.9f)
            {
                report.Error(
                    $"{conveyor.name}: belt material '{belt.name}' scrolls along {Format(axis)} but the piece " +
                    $"faces {Format(forward)} — the stripes run sideways or backwards under the luggage. " +
                    "Assign the belt material whose axis matches the facing.", conveyor);
            }
        }

        private static bool HasBeltSurfaceMaterial(Conveyor conveyor)
        {
            foreach (Collider collider in conveyor.GetComponentsInChildren<Collider>())
            {
                if (collider.isTrigger)
                    continue;

                PhysicsMaterial material = collider.sharedMaterial;
                if (material != null && material.name.Contains(BeltSurfaceMaterialName))
                    return true;
            }

            return false;
        }

        // A station is useless without its material, and so is one whose material no input station
        // in the scene hands out.
        private static void ValidateStations(Scene scene, Report report)
        {
            HashSet<StationMaterial> handedOut = new();
            foreach (InputStation input in FindInScene<InputStation>(scene))
            {
                if (input.Material == null)
                    report.Error($"{input.name}: InputStation has no material to hand out.", input);
                else
                    handedOut.Add(input.Material);
            }

            foreach (Station station in FindInScene<Station>(scene))
            {
                if (station.RequiredMaterial == null)
                    report.Error($"{station.name}: Station has no requiredMaterial — it can never be stocked.", station);
                else if (!handedOut.Contains(station.RequiredMaterial))
                    report.Error($"{station.name}: no InputStation in the scene hands out '{station.RequiredMaterial.name}'.", station);

                if (ReadObject<Transform>(station, "itemSlot") == null)
                    report.Warn($"{station.name}: Station has no itemSlot — items will sit at its pivot.", station);
            }
        }

        private static void ValidateGates(Scene scene, Report report)
        {
            List<DeliveryGate> gates = FindInScene<DeliveryGate>(scene);
            if (gates.Count == 0)
            {
                report.Error($"{scene.name}: no DeliveryGate — items can never be delivered.", null);
                return;
            }

            foreach (DeliveryGate gate in gates)
            {
                if (!gate.GetComponents<Collider>().Any(collider => collider.isTrigger))
                    report.Error($"{gate.name}: DeliveryGate has no trigger collider on its own object — nothing can enter it.", gate);
            }

            // Gates are told apart by number.
            foreach (IGrouping<int, DeliveryGate> same in gates.GroupBy(gate => gate.Number).Where(group => group.Count() > 1))
                report.Error($"{scene.name}: {same.Count()} DeliveryGates share number {same.Key} — each gate needs its own.", same.First());
        }

        // Orders that ask for wrapping or a tag need a machine that does it. ValidateStations checks that
        // the machine's material is handed out.
        private static void ValidateOrderMachines(Scene scene, LevelConfig config, Report report)
        {
            if (config == null)
                return;

            if (config.orderWrapChance > 0f && FindInScene<WrappingMachine>(scene).Count == 0)
                report.Error($"{scene.name}: '{config.name}' has orders that need wrapping but there is no WrappingMachine — they can never be filled.", null);
            if (config.orderTagChance > 0f && FindInScene<TagMachine>(scene).Count == 0)
                report.Error($"{scene.name}: '{config.name}' has orders that need a tag but there is no TagMachine — they can never be filled.", null);
        }

        private static List<T> FindInScene<T>(Scene scene) where T : Component
        {
            List<T> found = new();
            foreach (GameObject root in scene.GetRootGameObjects())
                found.AddRange(root.GetComponentsInChildren<T>(true));

            return found;
        }

        private static TObject ReadObject<TObject>(Component component, string propertyName) where TObject : Object
        {
            SerializedProperty property = new SerializedObject(component).FindProperty(propertyName);
            return property?.objectReferenceValue as TObject;
        }

        private static bool Approximately(float a, float b) => Mathf.Abs(a - b) < HeightTolerance;

        private static string Format(Vector3 value) => $"({value.x:0.###}, {value.y:0.###}, {value.z:0.###})";
    }
}
