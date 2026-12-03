using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Pooled feedback: spark bursts, confetti, floating score text. No Instantiate/Destroy per event.
public class Fx : MonoBehaviour
{
    ParticleSystem sparks;
    readonly List<TextMeshPro> texts = new();
    readonly List<float> textAge = new();
    readonly List<Vector3> textStart = new();
    int nextText;
    Camera cam;

    public void Build(Camera camera)
    {
        cam = camera;
        var go = new GameObject("Sparks");
        go.transform.SetParent(transform, false);
        sparks = go.AddComponent<ParticleSystem>();
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = sparks.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
        main.gravityModifier = 0.08f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        var emission = sparks.emission;
        emission.rateOverTime = 0f;
        var shape = sparks.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.1f;
        var sol = sparks.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = new Material(Shader.Find("Sprites/Default"));

        for (int i = 0; i < 12; i++)
        {
            var t = new GameObject("FloatText").AddComponent<TextMeshPro>();
            t.transform.SetParent(transform, false);
            t.fontSize = 6f;
            t.fontStyle = FontStyles.Bold;
            t.alignment = TextAlignmentOptions.Center;
            t.rectTransform.sizeDelta = new Vector2(4f, 1f);
            t.outlineWidth = 0.2f;
            t.outlineColor = Palette.Shadow;
            t.gameObject.SetActive(false);
            texts.Add(t);
            textAge.Add(99f);
            textStart.Add(Vector3.zero);
        }
    }

    public void Burst(Vector3 pos, Color color, int count = 10, float speed = 3f)
    {
        var ep = new ParticleSystem.EmitParams { position = pos, applyShapeToPosition = true };
        for (int i = 0; i < count; i++)
        {
            var dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) * 0.6f;
            ep.velocity = dir.normalized * speed * Random.Range(0.6f, 1.2f);
            ep.startColor = Color.Lerp(color, Palette.Light, Random.Range(0f, 0.25f));
            sparks.Emit(ep, 1);
        }
    }

    public void Confetti(Vector3 pos, int count = 45)
    {
        var colors = new[] { Palette.Accent, Palette.Primary, Palette.Secondary };
        var ep = new ParticleSystem.EmitParams { position = pos, applyShapeToPosition = true };
        for (int i = 0; i < count; i++)
        {
            var dir = Quaternion.Euler(Random.Range(-35f, 35f), Random.Range(0f, 360f), 0f) * Vector3.up;
            ep.velocity = dir * Random.Range(4f, 7f);
            ep.startColor = colors[i % colors.Length];
            ep.startLifetime = 1.2f;
            ep.startSize = Random.Range(0.12f, 0.2f);
            sparks.Emit(ep, 1);
        }
    }

    public void FloatText(string s, Vector3 pos, Color color)
    {
        var t = texts[nextText];
        t.gameObject.SetActive(true);
        t.text = s;
        t.color = color;
        textAge[nextText] = 0f;
        textStart[nextText] = pos + Vector3.up * 0.6f;
        nextText = (nextText + 1) % texts.Count;
    }

    void LateUpdate()
    {
        for (int i = 0; i < texts.Count; i++)
        {
            if (textAge[i] > 0.6f) { if (texts[i].gameObject.activeSelf) texts[i].gameObject.SetActive(false); continue; }
            textAge[i] += Time.deltaTime;
            float k = Mathf.Clamp01(textAge[i] / 0.6f);
            var t = texts[i];
            t.transform.position = textStart[i] + Vector3.up * (0.8f * Ease.OutCubic(k));
            if (cam) t.transform.rotation = cam.transform.rotation;
            t.alpha = 1f - k * k;
            t.transform.localScale = Vector3.one * (k < 0.15f ? Mathf.Lerp(0.6f, 1.1f, k / 0.15f) : 1f);
        }
    }

    public int ParticleCount => sparks ? sparks.particleCount : 0;
}
