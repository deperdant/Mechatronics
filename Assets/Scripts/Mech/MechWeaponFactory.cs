using UnityEngine;

namespace MechVR
{
    public enum MechWeaponArchetype
    {
        CyberPistol = 0,
        PulseRifle = 1,
        AegisRiotShield = 2,
        HoloBarrierShield = 3,
        PlasmaDagger = 4,
        CyberBlade = 5
    }

    public static class MechWeaponFactory
    {
        private static Shader _litShader;
        private static readonly System.Collections.Generic.Dictionary<string, Material> _matCache = new System.Collections.Generic.Dictionary<string, Material>();

        private static Material MakeMat(Color color, float metallic = 0.35f, float smoothness = 0.5f, Color? emission = null, bool transparent = false)
        {
            string key = $"{(Color32)color}_{metallic:F2}_{smoothness:F2}_{(emission.HasValue ? ((Color32)emission.Value).ToString() : "none")}_{transparent}";
            if (_matCache.TryGetValue(key, out var cached) && cached != null) return cached;

            if (_litShader == null)
                _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            var mat = new Material(_litShader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (transparent)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.renderQueue = 3000;
            }

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            _matCache[key] = mat;
            return mat;
        }

        private static bool TryAttachStylizedVisual(Transform parent, string prefabName)
        {
            if (!MechModelStyleManager.UseStylizedModels) return false;

            var prefab = Resources.Load<GameObject>("StylizedWeapons/" + prefabName);
            if (prefab == null) return false;

            var inst = Object.Instantiate(prefab, parent, false);
            inst.name = "StylizedVisual_" + prefabName;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            return true;
        }

        public static void RebuildWeaponVisuals(MechWeapon weapon, MechWeaponArchetype archetype, bool useStylized)
        {
            if (weapon == null) return;
            var t = weapon.transform;
            for (int c = t.childCount - 1; c >= 0; c--)
            {
                var child = t.GetChild(c);
                if (child.name == "MuzzlePoint" || child.name.Contains("Audio")) continue;
                if (Application.isPlaying) Object.Destroy(child.gameObject);
                else Object.DestroyImmediate(child.gameObject);
            }

            bool prev = MechModelStyleManager.UseStylizedModels;
            if (useStylized)
            {
                string resName = archetype switch
                {
                    MechWeaponArchetype.CyberPistol => "CyberPistol",
                    MechWeaponArchetype.PulseRifle => "PulseRifle",
                    MechWeaponArchetype.AegisRiotShield => "AegisRiotShield",
                    MechWeaponArchetype.HoloBarrierShield => "HoloBarrierShield",
                    MechWeaponArchetype.CyberBlade => "CyberBlade",
                    _ => "PlasmaDagger"
                };
                var prefab = Resources.Load<GameObject>("StylizedWeapons/" + resName);
                if (prefab != null)
                {
                    var inst = Object.Instantiate(prefab, t, false);
                    inst.name = "StylizedVisual_" + resName;
                    inst.transform.localPosition = Vector3.zero;
                    inst.transform.localRotation = Quaternion.identity;
                    inst.transform.localScale = Vector3.one;
                    foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                    {
                        if (Application.isPlaying) Object.Destroy(col);
                        else Object.DestroyImmediate(col);
                    }
                    return;
                }
            }

            switch (archetype)
            {
                case MechWeaponArchetype.CyberPistol:
                    BuildClassicCyberPistolParts(t);
                    break;
                case MechWeaponArchetype.PulseRifle:
                    BuildClassicPulseRifleParts(t);
                    break;
                case MechWeaponArchetype.AegisRiotShield:
                    BuildClassicAegisShieldParts(t);
                    break;
                case MechWeaponArchetype.HoloBarrierShield:
                    BuildClassicHoloShieldParts(t);
                    break;
                case MechWeaponArchetype.CyberBlade:
                    BuildClassicCyberBladeParts(t);
                    break;
                default:
                    BuildClassicPlasmaDaggerParts(t);
                    break;
            }
            _ = prev;
        }

        private static void BuildClassicCyberPistolParts(Transform t)
        {
            var carbon = MakeMat(new Color(0.10f, 0.11f, 0.15f), 0.7f, 0.6f);
            var darkFrame = MakeMat(new Color(0.05f, 0.06f, 0.09f), 0.5f, 0.45f);
            var magentaGlow = MakeMat(new Color(1.0f, 0.14f, 0.62f), 0.2f, 0.8f, new Color(1.0f, 0.14f, 0.62f) * 2.4f);
            var steel = MakeMat(new Color(0.55f, 0.62f, 0.72f), 0.85f, 0.75f);

            AddPart(t, "Slide", PrimitiveType.Cube, new Vector3(0f, 0.38f, 0.42f), new Vector3(0.42f, 0.42f, 1.95f), carbon);
            AddPart(t, "Receiver", PrimitiveType.Cube, new Vector3(0f, 0.10f, 0.32f), new Vector3(0.36f, 0.26f, 1.65f), darkFrame);
            AddPart(t, "BarrelTip", PrimitiveType.Cylinder, new Vector3(0f, 0.38f, 1.48f), new Vector3(0.22f, 0.25f, 0.22f), steel, new Vector3(90f, 0f, 0f));
            AddPart(t, "Grip", PrimitiveType.Cube, new Vector3(0f, -0.35f, -0.22f), new Vector3(0.34f, 0.92f, 0.46f), darkFrame, new Vector3(-16f, 0f, 0f));
            AddPart(t, "MagBase", PrimitiveType.Cube, new Vector3(0f, -0.82f, -0.35f), new Vector3(0.36f, 0.18f, 0.52f), magentaGlow, new Vector3(-16f, 0f, 0f));
            AddPart(t, "TriggerGuard", PrimitiveType.Cube, new Vector3(0f, -0.16f, 0.22f), new Vector3(0.16f, 0.08f, 0.52f), darkFrame);
            AddPart(t, "RailStripL", PrimitiveType.Cube, new Vector3(-0.22f, 0.38f, 0.55f), new Vector3(0.03f, 0.12f, 1.15f), magentaGlow);
            AddPart(t, "RailStripR", PrimitiveType.Cube, new Vector3(0.22f, 0.38f, 0.55f), new Vector3(0.03f, 0.12f, 1.15f), magentaGlow);
            AddPart(t, "FrontSight", PrimitiveType.Cube, new Vector3(0f, 0.64f, 1.28f), new Vector3(0.08f, 0.12f, 0.12f), magentaGlow);
        }

        private static void BuildClassicPulseRifleParts(Transform t)
        {
            var bodyMat = MakeMat(new Color(0.09f, 0.11f, 0.15f), 0.65f, 0.55f);
            var darkSteel = MakeMat(new Color(0.05f, 0.06f, 0.08f), 0.75f, 0.55f);
            var cyanGlow = MakeMat(new Color(0.08f, 0.94f, 1.0f), 0.1f, 0.85f, new Color(0.08f, 0.94f, 1.0f) * 2.6f);
            var magentaTrim = MakeMat(new Color(1.0f, 0.14f, 0.62f), 0.3f, 0.65f, new Color(1.0f, 0.14f, 0.62f) * 1.6f);

            AddPart(t, "MainBody", PrimitiveType.Cube, new Vector3(0f, 0.25f, 0.45f), new Vector3(0.46f, 0.62f, 2.75f), bodyMat);
            AddPart(t, "BarrelShroud", PrimitiveType.Cube, new Vector3(0f, 0.32f, 2.15f), new Vector3(0.32f, 0.36f, 1.25f), darkSteel);
            AddPart(t, "Barrel", PrimitiveType.Cylinder, new Vector3(0f, 0.32f, 2.85f), new Vector3(0.18f, 0.45f, 0.18f), darkSteel, new Vector3(90f, 0f, 0f));
            AddPart(t, "MuzzleBrake", PrimitiveType.Cube, new Vector3(0f, 0.32f, 3.25f), new Vector3(0.28f, 0.32f, 0.36f), magentaTrim);
            AddPart(t, "TopRail", PrimitiveType.Cube, new Vector3(0f, 0.68f, 0.65f), new Vector3(0.24f, 0.14f, 2.1f), darkSteel);
            AddPart(t, "HoloScope", PrimitiveType.Cube, new Vector3(0f, 0.86f, 0.65f), new Vector3(0.30f, 0.28f, 0.72f), darkSteel);
            AddPart(t, "HoloLens", PrimitiveType.Cube, new Vector3(0f, 0.86f, 1.02f), new Vector3(0.22f, 0.18f, 0.05f), cyanGlow);
            AddPart(t, "PistolGrip", PrimitiveType.Cube, new Vector3(0f, -0.32f, 0.12f), new Vector3(0.32f, 0.82f, 0.40f), darkSteel, new Vector3(-14f, 0f, 0f));
            AddPart(t, "ForeGrip", PrimitiveType.Cube, new Vector3(0f, -0.22f, 1.45f), new Vector3(0.28f, 0.62f, 0.32f), darkSteel, new Vector3(12f, 0f, 0f));
            AddPart(t, "RearMag", PrimitiveType.Cube, new Vector3(0f, -0.35f, -0.68f), new Vector3(0.36f, 0.95f, 0.56f), magentaTrim, new Vector3(10f, 0f, 0f));
            AddPart(t, "AmmoStripL", PrimitiveType.Cube, new Vector3(-0.24f, 0.34f, 0.55f), new Vector3(0.03f, 0.10f, 1.55f), cyanGlow);
            AddPart(t, "AmmoStripR", PrimitiveType.Cube, new Vector3(0.24f, 0.34f, 0.55f), new Vector3(0.03f, 0.10f, 1.55f), cyanGlow);
        }

        private static void BuildClassicAegisShieldParts(Transform t)
        {
            var armorPlate = MakeMat(new Color(0.09f, 0.11f, 0.15f), 0.7f, 0.55f);
            var darkTrim = MakeMat(new Color(0.05f, 0.06f, 0.08f), 0.55f, 0.45f);
            var magentaAccent = MakeMat(new Color(1.0f, 0.14f, 0.62f), 0.25f, 0.7f, new Color(1.0f, 0.14f, 0.62f) * 1.8f);
            var cyanVisor = MakeMat(new Color(0.08f, 0.94f, 1.0f), 0.1f, 0.9f, new Color(0.08f, 0.94f, 1.0f) * 2.6f);

            AddPart(t, "MainArmor", PrimitiveType.Cube, new Vector3(0f, 0.10f, 0.42f), new Vector3(2.45f, 3.65f, 0.24f), armorPlate);
            AddPart(t, "TopWing", PrimitiveType.Cube, new Vector3(0f, 1.85f, 0.32f), new Vector3(2.10f, 0.55f, 0.22f), darkTrim, new Vector3(-20f, 0f, 0f));
            AddPart(t, "BottomWing", PrimitiveType.Cube, new Vector3(0f, -1.68f, 0.32f), new Vector3(2.10f, 0.55f, 0.22f), darkTrim, new Vector3(20f, 0f, 0f));
            AddPart(t, "CenterRib", PrimitiveType.Cube, new Vector3(0f, 0.05f, 0.56f), new Vector3(0.36f, 3.20f, 0.12f), darkTrim);
            AddPart(t, "NeonBandTop", PrimitiveType.Cube, new Vector3(0f, 1.38f, 0.55f), new Vector3(2.25f, 0.22f, 0.06f), magentaAccent);
            AddPart(t, "NeonBandBot", PrimitiveType.Cube, new Vector3(0f, -1.18f, 0.55f), new Vector3(2.25f, 0.22f, 0.06f), magentaAccent);
            AddPart(t, "VisorSlit", PrimitiveType.Cube, new Vector3(0f, 0.82f, 0.56f), new Vector3(1.55f, 0.26f, 0.08f), cyanVisor);
            AddPart(t, "RailL", PrimitiveType.Cube, new Vector3(-1.26f, 0.10f, 0.42f), new Vector3(0.16f, 3.45f, 0.34f), darkTrim);
            AddPart(t, "RailR", PrimitiveType.Cube, new Vector3(1.26f, 0.10f, 0.42f), new Vector3(0.16f, 3.45f, 0.34f), darkTrim);
            AddPart(t, "ArmBrace", PrimitiveType.Cube, new Vector3(0f, 0f, 0.10f), new Vector3(0.45f, 0.85f, 0.36f), darkTrim);
        }

        private static void BuildClassicHoloShieldParts(Transform t)
        {
            var carbonBase = MakeMat(new Color(0.08f, 0.10f, 0.14f), 0.65f, 0.65f);
            var cyanEmitter = MakeMat(new Color(0.08f, 0.94f, 1.0f), 0.15f, 0.85f, new Color(0.08f, 0.94f, 1.0f) * 2.2f);
            var holoCore = MakeMat(new Color(0.08f, 0.90f, 1.0f, 0.42f), 0.0f, 0.9f, new Color(0.08f, 0.88f, 1.0f) * 2.2f, transparent: true);
            var holoRim = MakeMat(new Color(1.0f, 0.16f, 0.65f), 0.1f, 0.9f, new Color(1.0f, 0.16f, 0.65f) * 2.8f);

            AddPart(t, "EmitterCore", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.15f), new Vector3(0.85f, 0.22f, 0.85f), carbonBase, new Vector3(90f, 0f, 0f));
            AddPart(t, "EmitterRing", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.32f), new Vector3(0.55f, 0.12f, 0.55f), cyanEmitter, new Vector3(90f, 0f, 0f));

            AddPart(t, "HoloBarrier_A", PrimitiveType.Cube, new Vector3(0f, 0f, 0.55f), new Vector3(2.35f, 2.35f, 0.06f), holoCore);
            AddPart(t, "HoloBarrier_B", PrimitiveType.Cube, new Vector3(0f, 0f, 0.56f), new Vector3(2.35f, 2.35f, 0.06f), holoCore, new Vector3(0f, 0f, 45f));

            for (int i = 0; i < 4; i++)
            {
                float a = i * 45f;
                AddPart(t, $"HoloFrame_{i}", PrimitiveType.Cube, new Vector3(0f, 0f, 0.60f), new Vector3(2.65f, 0.10f, 0.07f), holoRim, new Vector3(0f, 0f, a));
            }
        }

        private static void BuildClassicPlasmaDaggerParts(Transform t)
        {
            var handle = MakeMat(new Color(0.08f, 0.10f, 0.14f), 0.6f, 0.5f);
            var blade = MakeMat(new Color(1.0f, 0.14f, 0.62f), 0.75f, 0.85f, new Color(1.0f, 0.14f, 0.62f) * 2.2f);

            AddPart(t, "Handle", PrimitiveType.Cube, new Vector3(0f, -0.35f, 0f), new Vector3(0.24f, 0.85f, 0.30f), handle);
            AddPart(t, "Guard", PrimitiveType.Cube, new Vector3(0f, 0.12f, 0f), new Vector3(0.50f, 0.14f, 0.36f), handle);
            AddPart(t, "Blade", PrimitiveType.Cube, new Vector3(0f, 1.15f, 0f), new Vector3(0.10f, 1.95f, 0.38f), blade);
        }

        private static void BuildClassicCyberBladeParts(Transform t)
        {
            var handle = MakeMat(new Color(0.08f, 0.10f, 0.14f), 0.6f, 0.5f);
            var blade = MakeMat(new Color(0.08f, 0.94f, 1.0f), 0.7f, 0.9f, new Color(0.08f, 0.94f, 1.0f) * 2.4f);

            AddPart(t, "Handle", PrimitiveType.Cube, new Vector3(0f, -0.45f, 0f), new Vector3(0.26f, 1.1f, 0.30f), handle);
            AddPart(t, "Guard", PrimitiveType.Cube, new Vector3(0f, 0.15f, 0f), new Vector3(0.95f, 0.20f, 0.42f), handle);
            AddPart(t, "Blade", PrimitiveType.Cube, new Vector3(0f, 2.25f, 0f), new Vector3(0.12f, 4.0f, 0.48f), blade);
        }

        public static MechWeaponArchetype GuessArchetype(MechWeapon w)
        {
            if (w == null) return MechWeaponArchetype.PlasmaDagger;
            string combined = (w.name + " " + w.WeaponName).ToLowerInvariant();
            if (combined.Contains("pistol") || combined.Contains("пистолет")) return MechWeaponArchetype.CyberPistol;
            if (combined.Contains("rifle") || combined.Contains("pulse") || combined.Contains("винтовка")) return MechWeaponArchetype.PulseRifle;
            if (combined.Contains("aegis") || combined.Contains("эгида")) return MechWeaponArchetype.AegisRiotShield;
            if (combined.Contains("holo") || combined.Contains("голо") || combined.Contains("барьер")) return MechWeaponArchetype.HoloBarrierShield;
            if (combined.Contains("blade") || combined.Contains("sword") || combined.Contains("клинок")) return MechWeaponArchetype.CyberBlade;
            return MechWeaponArchetype.PlasmaDagger;
        }

        private static GameObject AddPart(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat, Vector3? localEuler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (localEuler.HasValue) go.transform.localEulerAngles = localEuler.Value;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        public static MechWeapon CreateWeapon(MechWeaponArchetype archetype, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            switch (archetype)
            {
                case MechWeaponArchetype.CyberPistol:
                    return BuildCyberPistol(position, rotation, parent);
                case MechWeaponArchetype.PulseRifle:
                    return BuildPulseRifle(position, rotation, parent);
                case MechWeaponArchetype.AegisRiotShield:
                    return BuildAegisRiotShield(position, rotation, parent);
                case MechWeaponArchetype.HoloBarrierShield:
                    return BuildHoloBarrierShield(position, rotation, parent);
                case MechWeaponArchetype.CyberBlade:
                    return BuildCyberBlade(position, rotation, parent);
                default:
                    return BuildPlasmaDagger(position, rotation, parent);
            }
        }

        public static MechWeaponArchetype PickRandomCityArchetype()
        {

            float r = Random.value;
            if (r < 0.28f) return MechWeaponArchetype.PulseRifle;
            if (r < 0.54f) return MechWeaponArchetype.CyberPistol;
            if (r < 0.74f) return MechWeaponArchetype.AegisRiotShield;
            if (r < 0.90f) return MechWeaponArchetype.HoloBarrierShield;
            return r < 0.95f ? MechWeaponArchetype.CyberBlade : MechWeaponArchetype.PlasmaDagger;
        }

        private static MechWeapon SetupRoot(string name, Vector3 pos, Quaternion rot, Transform parent, Vector3 colliderCenter, Vector3 colliderSize)
        {
            var root = new GameObject(name);
            root.transform.position = pos;
            root.transform.rotation = rot;
            if (parent != null) root.transform.SetParent(parent, true);

            var bc = root.AddComponent<BoxCollider>();
            bc.center = colliderCenter;
            bc.size = colliderSize;
            bc.isTrigger = true;

            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.mass = 15f;

            return root.AddComponent<MechWeapon>();
        }

        private static MechWeapon BuildCyberPistol(Vector3 pos, Quaternion rot, Transform parent)
        {
            var weapon = SetupRoot("Weapon_Cyber_Pistol", pos, rot, parent, new Vector3(0f, 0.1f, 0.35f), new Vector3(0.75f, 1.35f, 2.2f));
            var t = weapon.transform;

            if (!TryAttachStylizedVisual(t, "CyberPistol"))
            {
                var carbon = MakeMat(new Color(0.10f, 0.11f, 0.15f), 0.7f, 0.6f);
                var darkFrame = MakeMat(new Color(0.05f, 0.06f, 0.09f), 0.5f, 0.45f);
                var magentaGlow = MakeMat(new Color(1.0f, 0.14f, 0.62f), 0.2f, 0.8f, new Color(1.0f, 0.14f, 0.62f) * 2.4f);
                var steel = MakeMat(new Color(0.55f, 0.62f, 0.72f), 0.85f, 0.75f);

                AddPart(t, "Slide", PrimitiveType.Cube, new Vector3(0f, 0.38f, 0.42f), new Vector3(0.42f, 0.42f, 1.95f), carbon);
                AddPart(t, "Receiver", PrimitiveType.Cube, new Vector3(0f, 0.10f, 0.32f), new Vector3(0.36f, 0.26f, 1.65f), darkFrame);
                AddPart(t, "BarrelTip", PrimitiveType.Cylinder, new Vector3(0f, 0.38f, 1.48f), new Vector3(0.22f, 0.25f, 0.22f), steel, new Vector3(90f, 0f, 0f));
                AddPart(t, "Grip", PrimitiveType.Cube, new Vector3(0f, -0.35f, -0.22f), new Vector3(0.34f, 0.92f, 0.46f), darkFrame, new Vector3(-16f, 0f, 0f));
                AddPart(t, "MagBase", PrimitiveType.Cube, new Vector3(0f, -0.82f, -0.35f), new Vector3(0.36f, 0.18f, 0.52f), magentaGlow, new Vector3(-16f, 0f, 0f));
                AddPart(t, "TriggerGuard", PrimitiveType.Cube, new Vector3(0f, -0.16f, 0.22f), new Vector3(0.16f, 0.08f, 0.52f), darkFrame);
                AddPart(t, "RailStripL", PrimitiveType.Cube, new Vector3(-0.22f, 0.38f, 0.55f), new Vector3(0.03f, 0.12f, 1.15f), magentaGlow);
                AddPart(t, "RailStripR", PrimitiveType.Cube, new Vector3(0.22f, 0.38f, 0.55f), new Vector3(0.03f, 0.12f, 1.15f), magentaGlow);
                AddPart(t, "FrontSight", PrimitiveType.Cube, new Vector3(0f, 0.64f, 1.28f), new Vector3(0.08f, 0.12f, 0.12f), magentaGlow);
            }

            var muzzle = new GameObject("MuzzlePoint").transform;
            muzzle.SetParent(t, false);
            muzzle.localPosition = new Vector3(0f, 0.38f, 1.75f);
            muzzle.localRotation = Quaternion.identity;

            weapon.ConfigureFirearm(
                name: "РЕЛЬС. ПИСТОЛЕТ V-9",
                fullAuto: false,
                dmg: 90f,
                cooldown: 0.28f,
                ammo: 18,
                reloadSec: 1.5f,
                muzzle: muzzle,
                tracerCol: new Color(1.0f, 0.16f, 0.68f),
                width: 0.22f,
                recoilP: -4.2f,
                recoilR: 2.2f,
                gripPos: new Vector3(0f, 0.06f, 0.74f),
                gripEuler: Vector3.zero
            );
            return weapon;
        }

        private static MechWeapon BuildPulseRifle(Vector3 pos, Quaternion rot, Transform parent)
        {
            var weapon = SetupRoot("Weapon_Pulse_Rifle", pos, rot, parent, new Vector3(0f, 0.15f, 0.9f), new Vector3(0.85f, 1.45f, 4.2f));
            var t = weapon.transform;

            if (!TryAttachStylizedVisual(t, "PulseRifle"))
            {
                var bodyMat = MakeMat(new Color(0.09f, 0.11f, 0.15f), 0.65f, 0.55f);
                var darkSteel = MakeMat(new Color(0.05f, 0.06f, 0.08f), 0.75f, 0.55f);
                var cyanGlow = MakeMat(new Color(0.08f, 0.94f, 1.0f), 0.1f, 0.85f, new Color(0.08f, 0.94f, 1.0f) * 2.6f);
                var magentaTrim = MakeMat(new Color(1.0f, 0.14f, 0.62f), 0.3f, 0.65f, new Color(1.0f, 0.14f, 0.62f) * 1.6f);

                AddPart(t, "MainBody", PrimitiveType.Cube, new Vector3(0f, 0.25f, 0.45f), new Vector3(0.46f, 0.62f, 2.75f), bodyMat);
                AddPart(t, "BarrelShroud", PrimitiveType.Cube, new Vector3(0f, 0.32f, 2.15f), new Vector3(0.32f, 0.36f, 1.25f), darkSteel);
                AddPart(t, "Barrel", PrimitiveType.Cylinder, new Vector3(0f, 0.32f, 2.85f), new Vector3(0.18f, 0.45f, 0.18f), darkSteel, new Vector3(90f, 0f, 0f));
                AddPart(t, "MuzzleBrake", PrimitiveType.Cube, new Vector3(0f, 0.32f, 3.25f), new Vector3(0.28f, 0.32f, 0.36f), magentaTrim);
                AddPart(t, "TopRail", PrimitiveType.Cube, new Vector3(0f, 0.68f, 0.65f), new Vector3(0.24f, 0.14f, 2.1f), darkSteel);
                AddPart(t, "HoloScope", PrimitiveType.Cube, new Vector3(0f, 0.86f, 0.65f), new Vector3(0.30f, 0.28f, 0.72f), darkSteel);
                AddPart(t, "HoloLens", PrimitiveType.Cube, new Vector3(0f, 0.86f, 1.02f), new Vector3(0.22f, 0.18f, 0.05f), cyanGlow);
                AddPart(t, "PistolGrip", PrimitiveType.Cube, new Vector3(0f, -0.32f, 0.12f), new Vector3(0.32f, 0.82f, 0.40f), darkSteel, new Vector3(-14f, 0f, 0f));
                AddPart(t, "ForeGrip", PrimitiveType.Cube, new Vector3(0f, -0.22f, 1.45f), new Vector3(0.28f, 0.62f, 0.32f), darkSteel, new Vector3(12f, 0f, 0f));
                AddPart(t, "RearMag", PrimitiveType.Cube, new Vector3(0f, -0.35f, -0.68f), new Vector3(0.36f, 0.95f, 0.56f), magentaTrim, new Vector3(10f, 0f, 0f));
                AddPart(t, "AmmoStripL", PrimitiveType.Cube, new Vector3(-0.24f, 0.34f, 0.55f), new Vector3(0.03f, 0.10f, 1.55f), cyanGlow);
                AddPart(t, "AmmoStripR", PrimitiveType.Cube, new Vector3(0.24f, 0.34f, 0.55f), new Vector3(0.03f, 0.10f, 1.55f), cyanGlow);
            }

            var muzzle = new GameObject("MuzzlePoint").transform;
            muzzle.SetParent(t, false);
            muzzle.localPosition = new Vector3(0f, 0.32f, 3.55f);
            muzzle.localRotation = Quaternion.identity;

            weapon.ConfigureFirearm(
                name: "ВИНТОВКА MK-9",
                fullAuto: true,
                dmg: 36f,
                cooldown: 0.11f,
                ammo: 45,
                reloadSec: 1.9f,
                muzzle: muzzle,
                tracerCol: new Color(0.08f, 0.94f, 1.0f),
                width: 0.16f,
                recoilP: -1.9f,
                recoilR: 1.1f,
                gripPos: new Vector3(0f, 0.08f, 0.68f),
                gripEuler: Vector3.zero
            );
            return weapon;
        }

        private static MechWeapon BuildAegisRiotShield(Vector3 pos, Quaternion rot, Transform parent)
        {
            var weapon = SetupRoot("Weapon_Aegis_Shield", pos, rot, parent, new Vector3(0f, 0.1f, 0.35f), new Vector3(2.8f, 4.1f, 0.9f));
            var t = weapon.transform;

            if (!TryAttachStylizedVisual(t, "AegisRiotShield"))
            {
                var armorPlate = MakeMat(new Color(0.09f, 0.11f, 0.15f), 0.7f, 0.55f);
                var darkTrim = MakeMat(new Color(0.05f, 0.06f, 0.08f), 0.55f, 0.45f);
                var magentaAccent = MakeMat(new Color(1.0f, 0.14f, 0.62f), 0.25f, 0.7f, new Color(1.0f, 0.14f, 0.62f) * 1.8f);
                var cyanVisor = MakeMat(new Color(0.08f, 0.94f, 1.0f), 0.1f, 0.9f, new Color(0.08f, 0.94f, 1.0f) * 2.6f);

                AddPart(t, "MainArmor", PrimitiveType.Cube, new Vector3(0f, 0.10f, 0.42f), new Vector3(2.45f, 3.65f, 0.24f), armorPlate);
                AddPart(t, "TopWing", PrimitiveType.Cube, new Vector3(0f, 1.85f, 0.32f), new Vector3(2.10f, 0.55f, 0.22f), darkTrim, new Vector3(-20f, 0f, 0f));
                AddPart(t, "BottomWing", PrimitiveType.Cube, new Vector3(0f, -1.68f, 0.32f), new Vector3(2.10f, 0.55f, 0.22f), darkTrim, new Vector3(20f, 0f, 0f));
                AddPart(t, "CenterRib", PrimitiveType.Cube, new Vector3(0f, 0.05f, 0.56f), new Vector3(0.36f, 3.20f, 0.12f), darkTrim);
                AddPart(t, "NeonBandTop", PrimitiveType.Cube, new Vector3(0f, 1.38f, 0.55f), new Vector3(2.25f, 0.22f, 0.06f), magentaAccent);
                AddPart(t, "NeonBandBot", PrimitiveType.Cube, new Vector3(0f, -1.18f, 0.55f), new Vector3(2.25f, 0.22f, 0.06f), magentaAccent);
                AddPart(t, "VisorSlit", PrimitiveType.Cube, new Vector3(0f, 0.82f, 0.56f), new Vector3(1.55f, 0.26f, 0.08f), cyanVisor);
                AddPart(t, "RailL", PrimitiveType.Cube, new Vector3(-1.26f, 0.10f, 0.42f), new Vector3(0.16f, 3.45f, 0.34f), darkTrim);
                AddPart(t, "RailR", PrimitiveType.Cube, new Vector3(1.26f, 0.10f, 0.42f), new Vector3(0.16f, 3.45f, 0.34f), darkTrim);
                AddPart(t, "ArmBrace", PrimitiveType.Cube, new Vector3(0f, 0f, 0.10f), new Vector3(0.45f, 0.85f, 0.36f), darkTrim);
            }

            weapon.ConfigureShield(
                name: "ЩИТ «ЭГИДА»",
                shieldHp: 450f,
                reduction: 0.85f,
                rechargePerSec: 0f,
                flashCol: new Color(0.08f, 0.94f, 1.0f),
                gripPos: new Vector3(0f, 0.12f, 0.95f),
                gripEuler: Vector3.zero
            );
            return weapon;
        }

        private static MechWeapon BuildHoloBarrierShield(Vector3 pos, Quaternion rot, Transform parent)
        {
            var weapon = SetupRoot("Weapon_Holo_Shield", pos, rot, parent, new Vector3(0f, 0f, 0.38f), new Vector3(3.0f, 3.0f, 0.85f));
            var t = weapon.transform;

            if (!TryAttachStylizedVisual(t, "HoloBarrierShield"))
            {
                var carbonBase = MakeMat(new Color(0.08f, 0.10f, 0.14f), 0.65f, 0.65f);
                var cyanEmitter = MakeMat(new Color(0.08f, 0.94f, 1.0f), 0.15f, 0.85f, new Color(0.08f, 0.94f, 1.0f) * 2.2f);
                var holoCore = MakeMat(new Color(0.08f, 0.90f, 1.0f, 0.42f), 0.0f, 0.9f, new Color(0.08f, 0.88f, 1.0f) * 2.2f, transparent: true);
                var holoRim = MakeMat(new Color(1.0f, 0.16f, 0.65f), 0.1f, 0.9f, new Color(1.0f, 0.16f, 0.65f) * 2.8f);

                AddPart(t, "EmitterCore", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.15f), new Vector3(0.85f, 0.22f, 0.85f), carbonBase, new Vector3(90f, 0f, 0f));
                AddPart(t, "EmitterRing", PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.32f), new Vector3(0.55f, 0.12f, 0.55f), cyanEmitter, new Vector3(90f, 0f, 0f));

                AddPart(t, "HoloBarrier_A", PrimitiveType.Cube, new Vector3(0f, 0f, 0.55f), new Vector3(2.35f, 2.35f, 0.06f), holoCore);
                AddPart(t, "HoloBarrier_B", PrimitiveType.Cube, new Vector3(0f, 0f, 0.56f), new Vector3(2.35f, 2.35f, 0.06f), holoCore, new Vector3(0f, 0f, 45f));

                for (int i = 0; i < 4; i++)
                {
                    float a = i * 45f;
                    AddPart(t, $"HoloFrame_{i}", PrimitiveType.Cube, new Vector3(0f, 0f, 0.60f), new Vector3(2.65f, 0.10f, 0.07f), holoRim, new Vector3(0f, 0f, a));
                }
            }

            weapon.ConfigureShield(
                name: "ГОЛО-БАРЬЕР",
                shieldHp: 380f,
                reduction: 0.90f,
                rechargePerSec: 16f,
                flashCol: new Color(1.0f, 0.16f, 0.65f),
                gripPos: new Vector3(0f, 0.12f, 0.95f),
                gripEuler: Vector3.zero
            );
            return weapon;
        }

        private static MechWeapon BuildPlasmaDagger(Vector3 pos, Quaternion rot, Transform parent)
        {
            var weapon = SetupRoot("Weapon_Plasma_Dagger", pos, rot, parent, new Vector3(0f, 0.7f, 0f), new Vector3(0.55f, 2.6f, 0.55f));
            var t = weapon.transform;
            if (!TryAttachStylizedVisual(t, "PlasmaDagger"))
            {
                var handle = MakeMat(new Color(0.08f, 0.10f, 0.14f), 0.6f, 0.5f);
                var blade = MakeMat(new Color(1.0f, 0.14f, 0.62f), 0.75f, 0.85f, new Color(1.0f, 0.14f, 0.62f) * 2.2f);

                AddPart(t, "Handle", PrimitiveType.Cube, new Vector3(0f, -0.35f, 0f), new Vector3(0.24f, 0.85f, 0.30f), handle);
                AddPart(t, "Guard", PrimitiveType.Cube, new Vector3(0f, 0.12f, 0f), new Vector3(0.50f, 0.14f, 0.36f), handle);
                AddPart(t, "Blade", PrimitiveType.Cube, new Vector3(0f, 1.15f, 0f), new Vector3(0.10f, 1.95f, 0.38f), blade);
            }

            weapon.ConfigureMelee("ПЛАЗМА-КИНЖАЛ", 45f, new Vector3(0f, 0.25f, 0.90f), new Vector3(42f, 0f, 0f));
            return weapon;
        }

        private static MechWeapon BuildCyberBlade(Vector3 pos, Quaternion rot, Transform parent)
        {
            var weapon = SetupRoot("Weapon_Cyber_Blade", pos, rot, parent, new Vector3(0f, 1.6f, 0f), new Vector3(0.75f, 4.8f, 0.75f));
            var t = weapon.transform;
            if (!TryAttachStylizedVisual(t, "CyberBlade"))
            {
                var handle = MakeMat(new Color(0.08f, 0.10f, 0.14f), 0.6f, 0.5f);
                var blade = MakeMat(new Color(0.08f, 0.94f, 1.0f), 0.7f, 0.9f, new Color(0.08f, 0.94f, 1.0f) * 2.4f);

                AddPart(t, "Handle", PrimitiveType.Cube, new Vector3(0f, -0.45f, 0f), new Vector3(0.26f, 1.1f, 0.30f), handle);
                AddPart(t, "Guard", PrimitiveType.Cube, new Vector3(0f, 0.15f, 0f), new Vector3(0.95f, 0.20f, 0.42f), handle);
                AddPart(t, "Blade", PrimitiveType.Cube, new Vector3(0f, 2.25f, 0f), new Vector3(0.12f, 4.0f, 0.48f), blade);
            }

            weapon.ConfigureMelee("КИБЕР-КЛИНОК", 75f, new Vector3(0f, 0.28f, 0.92f), new Vector3(45f, 0f, 0f));
            return weapon;
        }
    }
}

