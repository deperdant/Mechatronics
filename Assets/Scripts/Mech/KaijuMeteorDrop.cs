using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace MechVR
{

    public class KaijuMeteorDrop : MonoBehaviour
    {
        public static int ActiveDropsCount { get; private set; }

        private GameObject _enemyPrefab;
        private Vector3 _impactGroundPos;
        private Vector3 _finalSpawnPos;
        private Quaternion _finalSpawnRot;
        private float _fallDuration = 1.65f;
        private float _dropHeight = 155f;
        private Color _meteorColor = new Color(1.0f, 0.24f, 0.08f);
        private Color _plasmaAccent = new Color(1.0f, 0.14f, 0.58f);
        private bool _counted;

        private readonly List<UnityEngine.XR.InputDevice> _xrDevices = new List<UnityEngine.XR.InputDevice>();

        public static KaijuMeteorDrop Launch(
            GameObject enemyPrefab,
            Vector3 impactGroundPos,
            Vector3 finalSpawnPos,
            Quaternion finalSpawnRot,
            bool isSentinel = false,
            float fallDuration = 1.65f,
            Color? customMeteorColor = null,
            Color? customPlasmaAccent = null)
        {
            var go = new GameObject("KaijuMeteorDrop");
            go.transform.position = impactGroundPos;
            var drop = go.AddComponent<KaijuMeteorDrop>();
            drop._enemyPrefab = enemyPrefab;
            drop._impactGroundPos = impactGroundPos;
            drop._finalSpawnPos = finalSpawnPos;
            drop._finalSpawnRot = finalSpawnRot;
            drop._fallDuration = Mathf.Max(0.4f, fallDuration);
            if (customMeteorColor.HasValue && customPlasmaAccent.HasValue)
            {
                drop._meteorColor = customMeteorColor.Value;
                drop._plasmaAccent = customPlasmaAccent.Value;
            }
            else if (isSentinel)
            {
                drop._meteorColor = new Color(0.75f, 0.14f, 1.0f);
                drop._plasmaAccent = new Color(0.12f, 1.0f, 0.58f);
            }
            drop.Begin();
            return drop;
        }

        private void Begin()
        {
            _counted = true;
            ActiveDropsCount++;
            StartCoroutine(MeteorSequenceRoutine());
        }

        private void OnDestroy()
        {
            if (_counted)
            {
                _counted = false;
                ActiveDropsCount = Mathf.Max(0, ActiveDropsCount - 1);
            }
        }

        private static Shader _cachedUnlitShader;
        private static readonly System.Collections.Generic.Dictionary<string, Material> _unlitCache = new System.Collections.Generic.Dictionary<string, Material>();

        private static Material MakeUnlit(Color col, bool transparent = false)
        {
            string key = $"{(Color32)col}_{transparent}";
            if (_unlitCache.TryGetValue(key, out var cached) && cached != null) return cached;

            if (_cachedUnlitShader == null)
                _cachedUnlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            var mat = new Material(_cachedUnlitShader);
            mat.color = col;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (transparent)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.renderQueue = 3200;
            }
            _unlitCache[key] = mat;
            return mat;
        }

        private static GameObject MakeNoColPrimitive(PrimitiveType type, string name, Transform parent, Material mat)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            var c = g.GetComponent<Collider>();
            if (c != null) Destroy(c);
            if (parent != null) g.transform.SetParent(parent, false);
            if (mat != null) g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        private IEnumerator MeteorSequenceRoutine()
        {

            Vector3 skyOffset = new Vector3(Random.Range(-48f, 48f), _dropHeight, Random.Range(24f, 65f));
            Vector3 startPos = _impactGroundPos + skyOffset;
            Vector3 fallDir = (_impactGroundPos - startPos).normalized;

            var reticleRoot = new GameObject("ImpactReticle");
            reticleRoot.transform.position = _impactGroundPos + Vector3.up * 0.08f;
            var reticleMat = MakeUnlit(new Color(_plasmaAccent.r, _plasmaAccent.g, _plasmaAccent.b, 0.72f), transparent: true);
            var reticleDisc = MakeNoColPrimitive(PrimitiveType.Cylinder, "TargetDisc", reticleRoot.transform, reticleMat);
            reticleDisc.transform.localScale = new Vector3(13f, 0.04f, 13f);

            var laserMat = MakeUnlit(new Color(_plasmaAccent.r, _plasmaAccent.g, _plasmaAccent.b, 0.55f), transparent: true);
            var targetBeam = MakeNoColPrimitive(PrimitiveType.Cylinder, "TargetBeam", reticleRoot.transform, laserMat);
            targetBeam.transform.localPosition = new Vector3(0f, 35f, 0f);
            targetBeam.transform.localScale = new Vector3(0.24f, 35f, 0.24f);

            var meteorRoot = new GameObject("FlamingMeteor");
            meteorRoot.transform.position = startPos;
            meteorRoot.transform.rotation = Quaternion.LookRotation(fallDir, Vector3.up);

            var rockMat = MakeUnlit(new Color(0.14f, 0.08f, 0.12f));
            var fireCoreMat = MakeUnlit(_meteorColor);
            var flameTailMat = MakeUnlit(new Color(_plasmaAccent.r, _plasmaAccent.g, _plasmaAccent.b, 0.85f), transparent: true);
            var outerGlowMat = MakeUnlit(new Color(1.0f, 0.72f, 0.22f, 0.60f), transparent: true);

            var core = MakeNoColPrimitive(PrimitiveType.Sphere, "MeteorCore", meteorRoot.transform, fireCoreMat);
            core.transform.localScale = Vector3.one * 4.4f;

            var rock = MakeNoColPrimitive(PrimitiveType.Cube, "MeteorCrust", meteorRoot.transform, rockMat);
            rock.transform.localScale = new Vector3(3.6f, 3.3f, 3.8f);
            rock.transform.localEulerAngles = new Vector3(24f, 35f, 18f);

            var outerAura = MakeNoColPrimitive(PrimitiveType.Sphere, "MeteorAura", meteorRoot.transform, outerGlowMat);
            outerAura.transform.localScale = Vector3.one * 6.4f;

            var tailMain = MakeNoColPrimitive(PrimitiveType.Cylinder, "MeteorTailMain", meteorRoot.transform, flameTailMat);
            tailMain.transform.localPosition = new Vector3(0f, 0f, -14.5f);
            tailMain.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
            tailMain.transform.localScale = new Vector3(3.2f, 14f, 3.2f);

            var tailCore = MakeNoColPrimitive(PrimitiveType.Cylinder, "MeteorTailCore", meteorRoot.transform, outerGlowMat);
            tailCore.transform.localPosition = new Vector3(0f, 0f, -9.5f);
            tailCore.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
            tailCore.transform.localScale = new Vector3(1.8f, 9f, 1.8f);

            var meteorLightGo = new GameObject("MeteorLight");
            meteorLightGo.transform.SetParent(meteorRoot.transform, false);
            var meteorLight = meteorLightGo.AddComponent<Light>();
            meteorLight.type = LightType.Point;
            meteorLight.color = _meteorColor;
            meteorLight.range = 45f;
            meteorLight.intensity = 65f;

            MechSoundManager.Play3D(MechSfx.MeteorWhistle, _impactGroundPos + Vector3.up * 35f, 0.85f, 30f, 280f, 0.08f);
            float elapsed = 0f;
            float sparkTimer = 0f;
            while (elapsed < _fallDuration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / _fallDuration);

                float curve = Mathf.Pow(u, 2.15f);
                meteorRoot.transform.position = Vector3.Lerp(startPos, _impactGroundPos, curve);

                rock.transform.Rotate(240f * Time.deltaTime, 180f * Time.deltaTime, 150f * Time.deltaTime, Space.Self);
                float flicker = 0.88f + Mathf.Sin(Time.time * 42f) * 0.16f;
                outerAura.transform.localScale = Vector3.one * (6.4f * flicker);

                float discSize = Mathf.Lerp(14f, 5.2f, u);
                reticleDisc.transform.localScale = new Vector3(discSize, 0.04f, discSize);

                sparkTimer -= Time.deltaTime;
                if (sparkTimer <= 0f)
                {
                    sparkTimer = 0.06f;
                    SpawnTrailEmber(meteorRoot.transform.position + Random.insideUnitSphere * 2.0f, fireCoreMat);
                }

                yield return null;
            }

            Destroy(meteorRoot);
            Destroy(reticleRoot);

            TriggerImpactFeedback();
            StartCoroutine(ExplosionVfxRoutine());

            yield return new WaitForSeconds(0.12f);

            if (_enemyPrefab != null)
            {
                var spawned = Instantiate(_enemyPrefab, _finalSpawnPos, _finalSpawnRot);
                Vector3 targetScale = spawned.transform.localScale;
                spawned.transform.localScale = targetScale * 0.15f;

                float emergeDur = 0.45f;
                float et = 0f;
                while (et < emergeDur && spawned != null)
                {
                    et += Time.deltaTime;
                    float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(et / emergeDur), 3f);
                    spawned.transform.localScale = Vector3.Lerp(targetScale * 0.15f, targetScale, k);
                    yield return null;
                }
                if (spawned != null) spawned.transform.localScale = targetScale;
            }

            yield return new WaitForSeconds(1.5f);
            Destroy(gameObject);
        }

        private void SpawnTrailEmber(Vector3 pos, Material mat)
        {
            var ember = MakeNoColPrimitive(PrimitiveType.Cube, "MeteorEmber", null, mat);
            ember.transform.position = pos;
            ember.transform.localScale = Vector3.one * Random.Range(0.55f, 1.35f);
            ember.transform.rotation = Random.rotation;
            Destroy(ember, 0.42f);
        }

        private void TriggerImpactFeedback()
        {
            MechSoundManager.Play3D(MechSfx.MeteorExplosion, _impactGroundPos, 1.0f, 35f, 300f, 0.08f);
            var chassis = GameObject.Find("MechChassis");
            if (chassis != null)
            {
                float dist = Vector3.Distance(chassis.transform.position, _impactGroundPos);
                float strength = Mathf.Clamp(1.15f - dist / 130f, 0.25f, 1.0f);

                var platform = chassis.GetComponentInChildren<MechPlatformFeedback>(true);
                if (platform != null)
                {
                    platform.AddImpulse(-8.5f * strength, Random.Range(-6f, 6f) * strength, 1.8f * strength);
                }

                var bhaptics = chassis.GetComponent<MechBhapticsFeedback>();
                if (bhaptics != null)
                {
                    bhaptics.PlayMeteorImpact(_impactGroundPos);
                }
            }

            _xrDevices.Clear();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, _xrDevices);
            foreach (var dev in _xrDevices)
            {
                if (dev.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                {
                    dev.SendHapticImpulse(0, 0.72f, 0.28f);
                }
            }
        }

        private IEnumerator ExplosionVfxRoutine()
        {
            var vfxRoot = new GameObject("MeteorExplosionVFX");
            vfxRoot.transform.position = _impactGroundPos;

            var flashMat = MakeUnlit(new Color(1.0f, 0.94f, 0.78f, 0.96f), transparent: true);
            var flashSphere = MakeNoColPrimitive(PrimitiveType.Sphere, "ImpactFlash", vfxRoot.transform, flashMat);
            flashSphere.transform.localPosition = Vector3.up * 2.5f;
            flashSphere.transform.localScale = Vector3.one * 3.0f;

            var blastMat = MakeUnlit(new Color(_meteorColor.r, _meteorColor.g, _meteorColor.b, 0.85f), transparent: true);
            var blastSphere = MakeNoColPrimitive(PrimitiveType.Sphere, "PlasmaFireball", vfxRoot.transform, blastMat);
            blastSphere.transform.localPosition = Vector3.up * 3.5f;
            blastSphere.transform.localScale = Vector3.one * 4.0f;

            var waveMat = MakeUnlit(new Color(_plasmaAccent.r, _plasmaAccent.g, _plasmaAccent.b, 0.90f), transparent: true);
            var shockwave = MakeNoColPrimitive(PrimitiveType.Cylinder, "ShockwaveRing", vfxRoot.transform, waveMat);
            shockwave.transform.localPosition = Vector3.up * 0.25f;
            shockwave.transform.localScale = new Vector3(4f, 0.25f, 4f);

            var lightGo = new GameObject("ExplosionLight");
            lightGo.transform.SetParent(vfxRoot.transform, false);
            lightGo.transform.localPosition = Vector3.up * 5f;
            var expLight = lightGo.AddComponent<Light>();
            expLight.type = LightType.Point;
            expLight.color = _meteorColor;
            expLight.range = 65f;
            expLight.intensity = 130f;

            var debrisMat = MakeUnlit(_plasmaAccent);
            var debrisList = new List<(Transform tr, Vector3 vel)>();
            for (int i = 0; i < 16; i++)
            {
                var d = MakeNoColPrimitive(PrimitiveType.Cube, $"Debris_{i}", vfxRoot.transform, i % 2 == 0 ? debrisMat : blastMat);
                d.transform.localPosition = Vector3.up * 1.8f;
                d.transform.localScale = Vector3.one * Random.Range(0.75f, 1.9f);
                d.transform.rotation = Random.rotation;

                float ang = (i / 16f) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                float horiz = Random.Range(12f, 28f);
                Vector3 vel = new Vector3(Mathf.Cos(ang) * horiz, Random.Range(14f, 30f), Mathf.Sin(ang) * horiz);
                debrisList.Add((d.transform, vel));
            }

            float dur = 1.25f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);

                float fu = Mathf.Clamp01(t / 0.35f);
                flashSphere.transform.localScale = Vector3.one * Mathf.Lerp(3f, 22f, fu);
                SetMatAlpha(flashMat, 1f - fu);

                float bu = Mathf.Clamp01(t / 0.95f);
                blastSphere.transform.localScale = Vector3.one * Mathf.Lerp(4f, 19f, 1f - Mathf.Pow(1f - bu, 2f));
                blastSphere.transform.localPosition = Vector3.up * Mathf.Lerp(3.5f, 10.5f, bu);
                SetMatAlpha(blastMat, (1f - bu) * 0.85f);

                float wu = Mathf.Clamp01(t / 0.75f);
                float ringRad = Mathf.Lerp(4f, 32f, 1f - Mathf.Pow(1f - wu, 2f));
                shockwave.transform.localScale = new Vector3(ringRad, Mathf.Lerp(0.45f, 0.06f, wu), ringRad);
                SetMatAlpha(waveMat, (1f - wu) * 0.9f);

                expLight.intensity = Mathf.Lerp(130f, 0f, Mathf.Clamp01(t / 0.8f));

                for (int i = 0; i < debrisList.Count; i++)
                {
                    var item = debrisList[i];
                    item.vel += Vector3.down * (32f * Time.deltaTime);
                    item.tr.position += item.vel * Time.deltaTime;
                    item.tr.Rotate(200f * Time.deltaTime, 160f * Time.deltaTime, 120f * Time.deltaTime, Space.Self);
                    item.tr.localScale *= (1f - 0.65f * Time.deltaTime);
                    debrisList[i] = item;
                }

                yield return null;
            }

            Destroy(vfxRoot);
        }

        private static void SetMatAlpha(Material m, float alpha)
        {
            if (m == null) return;
            Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
            c.a = Mathf.Clamp01(alpha);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }
    }
}

