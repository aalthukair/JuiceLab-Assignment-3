using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;


public class BrickShatterModule : MonoBehaviour
{
    [Header("Look")]
    [Tooltip("Any material that uses vertex colour, e.g. Sprite-Unlit-Default.")]
    [SerializeField] private Material shardMaterial;
    [SerializeField] private int sortingOrder = 2;
    [Tooltip("Colour of the impact flash while hit-stop holds the frame.")]
    [SerializeField] private Color flashColor = new Color(1f, 0.98f, 0.94f, 1f);
    [Tooltip("Random brightness variation per shard, so the facets read as separate pieces.")]
    [Range(0f, 0.3f)]
    [SerializeField] private float facetShade = 0.12f;

    [Header("Fracture")]
    [Tooltip("Extra cut points along each long edge of the brick.")]
    [SerializeField] private int cutsLongEdge = 3;
    [Tooltip("Extra cut points along each short edge of the brick.")]
    [SerializeField] private int cutsShortEdge = 1;
    [Tooltip("How far each shard shrinks toward its own centre when the cracks open (0-1).")]
    [Range(0f, 0.3f)]
    [SerializeField] private float crackGap = 0.07f;

    [Header("Timing")]
    [Tooltip("Shortest flash (unscaled seconds), used even when hit-stop is off.")]
    [SerializeField] private float minFlashTime = 0.04f;
    [SerializeField] private float dissolveTime = 0.45f;
    [Tooltip("How long the brick colour takes to come back from the flash once it cracks.")]
    [SerializeField] private float colorReturnTime = 0.08f;
    [Tooltip("Spread of the dissolve, 0-1 of its length: shards far from the impact fade last.")]
    [Range(0f, 0.8f)]
    [SerializeField] private float dissolveSpread = 0.45f;

    [Header("Motion")]
    [Tooltip("How much the whole brick grows while it dissolves (0.12 = 12%).")]
    [SerializeField] private float expand = 0.12f;
    [Tooltip("Extra drift away from the impact point, in world units.")]
    [SerializeField] private float drift = 0.1f;
    [Tooltip("Largest turn of a shard over its life, in degrees.")]
    [SerializeField] private float maxSpin = 20f;
    [Tooltip("Shards shrink to this scale as they fade out.")]
    [Range(0f, 1f)]
    [SerializeField] private float endScale = 0.45f;
    [Tooltip("Tremble of the flashing brick during hit-stop, in world units.")]
    [SerializeField] private float flashTremble = 0.035f;

    [Header("Dust")]
    [SerializeField] private ParticleSystem dust;
    [SerializeField] private int dustCount = 10;
    [SerializeField] private Vector2 dustSpeed = new Vector2(0.25f, 0.8f);

    [Header("Pool")]
    [SerializeField] private int maxActive = 16;

    private class Shard
    {
        public Vector2 A, B, C;
        public Vector2 Centroid;
        public Vector2 DriftDir;
        public float Spin;
        public float Delay;
        public Color Color;
    }

    private class Shatter
    {
        public GameObject Go;
        public Mesh Mesh;
        public Vector3[] Vertices;
        public Color[] Colors;
        public readonly List<Shard> Shards = new List<Shard>();
        public Vector3 Center;
        public Vector2 HalfSize;
        public Color BaseColor;
        public float FlashElapsed;
        public float Time;
        public bool Cracked;
    }

    private readonly List<Shatter> active = new List<Shatter>();
    private readonly Stack<Shatter> pool = new Stack<Shatter>();
    private readonly List<Vector2> rim = new List<Vector2>();
    private readonly List<Vector2> inner = new List<Vector2>();

    private void OnEnable() => GameEvents.BrickDestroyed += OnBrickDestroyed;

    private void OnDisable()
    {
        GameEvents.BrickDestroyed -= OnBrickDestroyed;
        for (int i = active.Count - 1; i >= 0; i--) Recycle(active[i]);
        active.Clear();
    }

    private void OnBrickDestroyed(ImpactInfo info)
    {
        if (active.Count >= maxActive)
        {
            Recycle(active[0]);
            active.RemoveAt(0);
        }

        Shatter shatter = pool.Count > 0 ? pool.Pop() : CreateShatter();
        Build(shatter, info);
        active.Add(shatter);
    }

    private Shatter CreateShatter()
    {
        var go = new GameObject("Shatter");
        go.transform.SetParent(transform, false);

        var filter = go.AddComponent<MeshFilter>();
        var meshRenderer = go.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = shardMaterial;
        meshRenderer.sortingOrder = sortingOrder;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;

        var mesh = new Mesh { name = "ShatterMesh" };
        mesh.MarkDynamic();
        filter.sharedMesh = mesh;

        return new Shatter { Go = go, Mesh = mesh };
    }

    private void Build(Shatter s, ImpactInfo info)
    {
        s.Center = info.Center;
        s.HalfSize = info.Size * 0.5f;
        s.BaseColor = info.Color;
        s.FlashElapsed = 0f;
        s.Time = 0f;
        s.Cracked = false;
        s.Shards.Clear();

        float hx = s.HalfSize.x;
        float hy = s.HalfSize.y;

        // The fracture radiates from where the ball struck, pulled inside the brick
        // so the shards near the hit don't degenerate into slivers.
        Vector2 hit = info.Point - info.Center;
        hit.x = Mathf.Clamp(hit.x, -hx * 0.7f, hx * 0.7f);
        hit.y = Mathf.Clamp(hit.y, -hy * 0.6f, hy * 0.6f);

        // Rim points, counter-clockwise from the bottom-left corner. Corners are always included
        // so the shards tile the full rectangle.
        bool wide = hx >= hy;
        int cutsX = wide ? cutsLongEdge : cutsShortEdge;
        int cutsY = wide ? cutsShortEdge : cutsLongEdge;
        rim.Clear();
        AddEdge(new Vector2(-hx, -hy), new Vector2(hx, -hy), cutsX);
        AddEdge(new Vector2(hx, -hy), new Vector2(hx, hy), cutsY);
        AddEdge(new Vector2(hx, hy), new Vector2(-hx, hy), cutsX);
        AddEdge(new Vector2(-hx, hy), new Vector2(-hx, -hy), cutsY);

        // A jittered inner ring splits each wedge into a small inner piece and a larger outer one.
        inner.Clear();
        for (int i = 0; i < rim.Count; i++)
            inner.Add(Vector2.Lerp(hit, rim[i], Random.Range(0.35f, 0.6f)));

        float maxDistance = 0f;
        foreach (Vector2 corner in new[] { new Vector2(-hx, -hy), new Vector2(hx, -hy), new Vector2(hx, hy), new Vector2(-hx, hy) })
            maxDistance = Mathf.Max(maxDistance, Vector2.Distance(corner, hit));

        for (int i = 0; i < rim.Count; i++)
        {
            int next = (i + 1) % rim.Count;
            AddShard(s, hit, inner[i], inner[next], hit, maxDistance);
            AddShard(s, inner[i], rim[i], rim[next], hit, maxDistance);
            AddShard(s, inner[i], rim[next], inner[next], hit, maxDistance);
        }

        int vertexCount = s.Shards.Count * 3;
        if (s.Vertices == null || s.Vertices.Length != vertexCount)
        {
            s.Vertices = new Vector3[vertexCount];
            s.Colors = new Color[vertexCount];
            var triangles = new int[vertexCount];
            for (int i = 0; i < vertexCount; i++) triangles[i] = i;

            s.Mesh.Clear();
            s.Mesh.vertices = s.Vertices;
            s.Mesh.colors = s.Colors;
            s.Mesh.triangles = triangles;
        }

        // Generous fixed bounds: the shards only ever drift a little.
        s.Mesh.bounds = new Bounds(Vector3.zero, new Vector3(hx * 4f, hy * 4f, 1f));

        WriteIntact(s);
        s.Go.transform.position = s.Center;
        s.Go.SetActive(true);
    }

    private void AddEdge(Vector2 from, Vector2 to, int cuts)
    {
        rim.Add(from);
        for (int i = 1; i <= cuts; i++)
        {
            float t = (i + Random.Range(-0.3f, 0.3f)) / (cuts + 1);
            rim.Add(Vector2.Lerp(from, to, t));
        }
    }

    private void AddShard(Shatter s, Vector2 a, Vector2 b, Vector2 c, Vector2 hit, float maxDistance)
    {
        Vector2 centroid = (a + b + c) / 3f;
        Vector2 away = centroid - hit;
        Vector2 driftDir = away.sqrMagnitude > 0.0001f ? away.normalized : Random.insideUnitCircle.normalized;

        float distance01 = maxDistance > 0f ? away.magnitude / maxDistance : 0f;
        float shade = 1f + Random.Range(-facetShade, facetShade);
        Color color = s.BaseColor * shade;
        color.a = 1f;

        s.Shards.Add(new Shard
        {
            A = a,
            B = b,
            C = c,
            Centroid = centroid,
            DriftDir = driftDir,
            Spin = Random.Range(-maxSpin, maxSpin),
            Delay = Mathf.Clamp01(distance01 * dissolveSpread * 0.85f + Random.Range(0f, dissolveSpread * 0.15f)),
            Color = color
        });
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        float unscaledDt = Time.unscaledDeltaTime;

        for (int i = active.Count - 1; i >= 0; i--)
        {
            Shatter s = active[i];

            if (!s.Cracked)
            {
                s.FlashElapsed += unscaledDt;
                bool holding = HitStop.IsFrozen || s.FlashElapsed < minFlashTime;
                if (holding)
                {
                    // Tremble like a struck object during hitlag; unscaled so it moves while frozen.
                    float fade = 1f - Mathf.Clamp01(s.FlashElapsed / 0.12f);
                    s.Go.transform.position = s.Center + (Vector3)(Random.insideUnitCircle * (flashTremble * fade));
                    continue;
                }

                s.Cracked = true;
                s.Go.transform.position = s.Center;
                EmitDust(s);
            }

            s.Time += dt;
            float u = s.Time / dissolveTime;
            if (u >= 1f)
            {
                Recycle(s);
                active.RemoveAt(i);
                continue;
            }

            WriteDissolving(s, u);
        }
    }

    private void WriteIntact(Shatter s)
    {
        for (int i = 0; i < s.Shards.Count; i++)
        {
            Shard shard = s.Shards[i];
            int v = i * 3;
            s.Vertices[v] = shard.A;
            s.Vertices[v + 1] = shard.B;
            s.Vertices[v + 2] = shard.C;
            s.Colors[v] = s.Colors[v + 1] = s.Colors[v + 2] = flashColor;
        }

        s.Mesh.vertices = s.Vertices;
        s.Mesh.colors = s.Colors;
    }

    private void WriteDissolving(Shatter s, float u)
    {
        float grow = Easing.OutCubic(u);
        float colorReturn = Easing.OutQuad(Mathf.Clamp01(s.Time / colorReturnTime));
        float fadeSpan = Mathf.Max(0.05f, 1f - dissolveSpread);

        for (int i = 0; i < s.Shards.Count; i++)
        {
            Shard shard = s.Shards[i];

            float local = Mathf.Clamp01((u - shard.Delay) / fadeSpan);
            float fade = local * local * (3f - 2f * local);

            float scale = (1f - crackGap) * Mathf.Lerp(1f, endScale, fade);
            Vector2 position = shard.Centroid * (1f + expand * grow) + shard.DriftDir * (drift * grow);

            float angle = shard.Spin * grow * Mathf.Deg2Rad;
            float cos = Mathf.Cos(angle) * scale;
            float sin = Mathf.Sin(angle) * scale;

            int v = i * 3;
            s.Vertices[v] = Place(shard.A - shard.Centroid, position, cos, sin);
            s.Vertices[v + 1] = Place(shard.B - shard.Centroid, position, cos, sin);
            s.Vertices[v + 2] = Place(shard.C - shard.Centroid, position, cos, sin);

            Color color = Color.Lerp(flashColor, shard.Color, colorReturn);
            color.a = 1f - fade;
            s.Colors[v] = s.Colors[v + 1] = s.Colors[v + 2] = color;
        }

        s.Mesh.vertices = s.Vertices;
        s.Mesh.colors = s.Colors;
    }

    private static Vector3 Place(Vector2 local, Vector2 position, float cos, float sin)
    {
        return new Vector3(
            position.x + local.x * cos - local.y * sin,
            position.y + local.x * sin + local.y * cos,
            0f);
    }

    private void EmitDust(Shatter s)
    {
        if (dust == null) return;

        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < dustCount; i++)
        {
            Vector2 offset = new Vector2(
                Random.Range(-s.HalfSize.x, s.HalfSize.x),
                Random.Range(-s.HalfSize.y, s.HalfSize.y));

            Color color = Color.Lerp(s.BaseColor, Color.white, Random.Range(0f, 0.4f));
            color.a = 1f;

            emit.position = s.Center + (Vector3)offset;
            emit.velocity = (Vector3)(Random.insideUnitCircle.normalized * Random.Range(dustSpeed.x, dustSpeed.y));
            emit.startColor = color;
            dust.Emit(emit, 1);
        }
    }

    private void Recycle(Shatter s)
    {
        if (s.Go != null) s.Go.SetActive(false);
        pool.Push(s);
    }
}
