using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 관 안 도형·숫자 단서입니다. 판을 시작할 때마다 자물쇠 번호를 새로 만들고, 단서 그림을 그려 넣습니다.
/// - 도형 5개(원·세모·네모·별·마름모) 가운데 3개를 고르고, 숫자 1~9(6·9 제외, 뒤집으면 헷갈림)에서 서로 다른 3개를 짝지어 줍니다.
/// - 짝 그림 3장(도형 = 숫자)은 관 뚜껑·왼쪽 벽·오른쪽 벽에, 도형 3개를 일렬로 그린 순서 그림 1장은 양철통 앞면에 붙습니다.
/// - 순서 그림의 도형 순서대로 숫자를 읽으면 자물쇠 번호가 됩니다.
/// - 그림은 관 안쪽을 긁어 판 자국처럼 그립니다. 도형은 어둠 속에서도 희미하게 보이고,
///   숫자는 켜진 라이터 불꽃이 가까이 있을 때 불빛이 닿는 둥근 범위 안에서만 드러납니다(셰이더 BURIED/ClueReveal).
/// 자물쇠(CombinationLockPuzzle)는 Start에서 Code를 읽어 갑니다.
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class ShapeCodeClues : MonoBehaviour
{
    public enum Shape { Circle, Triangle, Square, Star, Diamond }

    [Header("연결")]
    [Tooltip("숫자를 비출 라이터. 불꽃 위치와 밝기를 셰이더에 넘깁니다.")]
    [SerializeField] private LighterController lighter;
    [SerializeField] private HintPresenter hint;
    [SerializeField] private GameFlowManager gameFlow;

    [Header("그림을 붙일 판")]
    [Tooltip("도형 = 숫자 짝 그림 3장(관 뚜껑, 왼쪽 벽, 오른쪽 벽)")]
    [SerializeField] private Renderer[] pairBoards = new Renderer[3];
    [Tooltip("도형 3개를 일렬로 그린 순서 그림(양철통 앞면)")]
    [SerializeField] private Renderer sequenceBoard;

    [Header("번호 만들기")]
    [Tooltip("0이면 판마다 무작위입니다. 0이 아니면 같은 번호가 나옵니다(시험용).")]
    [SerializeField] private int fixedSeed;
    [Tooltip("번호에 쓸 수 있는 숫자. 6·9는 거꾸로 보면 헷갈려 뺐습니다.")]
    [SerializeField] private string allowedDigits = "1234578";

    [Header("시작 안내")]
    [SerializeField] private bool showStartHint = true;
    [SerializeField, Min(0f)] private float startHintDelay = 2f;
    [SerializeField, Min(0f)] private float startHintDuration = 8f;
    [SerializeField, TextArea] private string startHintKorean = "라이터로 관 안을 비춰 보세요";
    [SerializeField, TextArea] private string startHintEnglish = "Light up the coffin with your lighter";

    private static readonly int RevealLightId = Shader.PropertyToID("_BuriedRevealLight");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

    private const int PairWidth = 512;
    private const int SequenceWidth = 768;
    private const int BoardHeight = 256;

    private bool generated;
    private string code = "000";
    private readonly Shape[] pairShapes = new Shape[3];   // 짝 그림 판마다 도형
    private readonly int[] pairDigits = new int[3];       // 짝 그림 판마다 숫자
    private readonly Shape[] sequence = new Shape[3];     // 순서 그림의 도형 순서
    private readonly List<Texture2D> textures = new List<Texture2D>();
    private System.Random random;
#if UNITY_EDITOR
    private bool editorTestLight;
#endif

    /// <summary>이번 판 자물쇠 번호(세 자리).</summary>
    public string Code
    {
        get
        {
            Generate();
            return code;
        }
    }

    private void Awake()
    {
        Generate();
        BuildBoards();
    }

    private void OnEnable()
    {
        if (gameFlow != null)
            gameFlow.StateChanged += OnGameStateChanged;
    }

    private void OnDisable()
    {
        if (gameFlow != null)
            gameFlow.StateChanged -= OnGameStateChanged;
        Shader.SetGlobalVector(RevealLightId, new Vector4(0f, -1000f, 0f, 0f));
    }

    private void OnDestroy()
    {
        foreach (Texture2D texture in textures)
        {
            if (texture != null)
                Destroy(texture);
        }

        textures.Clear();
    }

    private void Update()
    {
        Vector4 value = new Vector4(0f, -1000f, 0f, 0f);
        if (lighter != null && lighter.IsLit)
        {
            Vector3 flame = lighter.FlamePosition;
            value = new Vector4(flame.x, flame.y, flame.z, lighter.LightStrength);
        }

#if UNITY_EDITOR
        // 에디터 시험용: F9로 켜고 끕니다. 켜져 있으면 시선 앞 0.3m에 불빛이 있는 것처럼 숫자를 비춥니다(빌드에는 없음).
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null && keyboard.f9Key.wasPressedThisFrame)
        {
            editorTestLight = !editorTestLight;
            Debug.Log($"[단서] 에디터 시험용 불빛 {(editorTestLight ? "켬" : "끔")} (F9)", this);
        }

        Camera cam = Camera.main;
        if (editorTestLight && cam != null)
        {
            Vector3 p = cam.transform.position + cam.transform.forward * 0.3f;
            value = new Vector4(p.x, p.y, p.z, 1f);
        }
#endif

        Shader.SetGlobalVector(RevealLightId, value);
    }

    private void OnGameStateChanged(GameFlowManager.GameState newState)
    {
        if (newState == GameFlowManager.GameState.Playing && showStartHint && hint != null)
            hint.Show(startHintKorean, startHintEnglish, startHintDuration, startHintDelay);
    }

    // ───────────── 번호 만들기 ─────────────

    private void Generate()
    {
        if (generated)
            return;
        generated = true;

        random = fixedSeed != 0 ? new System.Random(fixedSeed) : new System.Random(Guid.NewGuid().GetHashCode());

        var shapes = new List<Shape>((Shape[])Enum.GetValues(typeof(Shape)));
        Shuffle(shapes);
        var digitPool = new List<int>();
        foreach (char c in allowedDigits)
        {
            if (c >= '0' && c <= '9' && !digitPool.Contains(c - '0'))
                digitPool.Add(c - '0');
        }

        if (digitPool.Count < 3)
            digitPool = new List<int> { 1, 2, 3, 4, 5, 7, 8 };
        Shuffle(digitPool);

        for (int i = 0; i < 3; i++)
        {
            pairShapes[i] = shapes[i];
            pairDigits[i] = digitPool[i];
        }

        // 순서 그림은 짝 그림 판 순서(뚜껑 → 왼쪽 → 오른쪽)와 다르게 섞습니다. 판을 차례로 읽기만 해서는 풀리지 않게 합니다.
        int[] order = { 0, 1, 2 };
        do
        {
            Shuffle(order);
        } while (order[0] == 0 && order[1] == 1 && order[2] == 2);

        var builder = new System.Text.StringBuilder(3);
        for (int i = 0; i < 3; i++)
        {
            sequence[i] = pairShapes[order[i]];
            builder.Append(pairDigits[order[i]]);
        }

        code = builder.ToString();
#if UNITY_EDITOR
        Debug.Log($"[단서] 이번 판 번호 {code} — 짝: {pairShapes[0]}={pairDigits[0]}, {pairShapes[1]}={pairDigits[1]}, " +
                  $"{pairShapes[2]}={pairDigits[2]} / 순서: {sequence[0]}, {sequence[1]}, {sequence[2]} (에디터에서만 보이는 기록)", this);
#endif
    }

    private void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    // ───────────── 그림 그리기 ─────────────

    private void BuildBoards()
    {
        for (int i = 0; i < pairBoards.Length && i < 3; i++)
        {
            if (pairBoards[i] == null)
                continue;
            var canvas = new ScratchCanvas(PairWidth, BoardHeight, random);
            canvas.DrawShape(pairShapes[i], new Vector2(128f, 128f), 82f, ScratchCanvas.ShapeChannel);
            // "=" 표시
            canvas.Line(new Vector2(226f, 146f), new Vector2(286f, 148f), 6f, ScratchCanvas.ShapeChannel);
            canvas.Line(new Vector2(226f, 110f), new Vector2(286f, 108f), 6f, ScratchCanvas.ShapeChannel);
            canvas.DrawDigit(pairDigits[i], new Vector2(384f, 128f), 84f, ScratchCanvas.NumberChannel);
            Apply(pairBoards[i], canvas.ToTexture($"ClueBoard_Pair{i}"));
        }

        if (sequenceBoard != null)
        {
            var canvas = new ScratchCanvas(SequenceWidth, BoardHeight, random);
            for (int i = 0; i < 3; i++)
            {
                float x = 128f + 256f * i;
                canvas.DrawShape(sequence[i], new Vector2(x, 150f), 70f, ScratchCanvas.ShapeChannel);
                // 숫자를 넣을 빈칸(밑줄)
                canvas.Line(new Vector2(x - 46f, 38f), new Vector2(x + 46f, 40f), 6f, ScratchCanvas.ShapeChannel);
            }

            // 도형 사이 화살표(왼쪽에서 오른쪽으로 읽음)
            for (int i = 0; i < 2; i++)
            {
                float x = 256f + 256f * i;
                canvas.Line(new Vector2(x - 26f, 150f), new Vector2(x + 22f, 150f), 5f, ScratchCanvas.ShapeChannel);
                canvas.Line(new Vector2(x + 22f, 150f), new Vector2(x + 6f, 164f), 5f, ScratchCanvas.ShapeChannel);
                canvas.Line(new Vector2(x + 22f, 150f), new Vector2(x + 6f, 136f), 5f, ScratchCanvas.ShapeChannel);
            }

            Apply(sequenceBoard, canvas.ToTexture("ClueBoard_Sequence"));
        }
    }

    private void Apply(Renderer board, Texture2D texture)
    {
        textures.Add(texture);
        var block = new MaterialPropertyBlock();
        board.GetPropertyBlock(block);
        block.SetTexture(MainTexId, texture);
        board.SetPropertyBlock(block);
    }

    /// <summary>
    /// 긁은 자국 그림판입니다. R 채널은 도형(어둠 속에서도 희미하게 보임), G 채널은 숫자(불빛에만 보임)입니다.
    /// 선은 부드러운 점을 촘촘히 찍어 그리고, 손으로 판 듯 조금씩 흔들리고 두 번 겹쳐 긋습니다.
    /// </summary>
    private sealed class ScratchCanvas
    {
        internal const int ShapeChannel = 0;
        internal const int NumberChannel = 1;

        private readonly int width;
        private readonly int height;
        private readonly float[][] channels;
        private readonly System.Random random;

        internal ScratchCanvas(int width, int height, System.Random random)
        {
            this.width = width;
            this.height = height;
            this.random = random;
            channels = new[] { new float[width * height], new float[width * height] };
        }

        private float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

        internal void Line(Vector2 a, Vector2 b, float thickness, int channel)
        {
            Polyline(new[] { a, b }, thickness, channel, false);
        }

        internal void Polyline(IList<Vector2> points, float thickness, int channel, bool closed)
        {
            // 첫 번째는 굵게, 두 번째는 조금 비껴 가늘게 긋습니다.
            Vector2 offset = new Vector2(Range(-2.5f, 2.5f), Range(-2.5f, 2.5f));
            Stroke(points, thickness, channel, closed, Vector2.zero, 1f);
            Stroke(points, thickness * 0.55f, channel, closed, offset, 0.75f);
        }

        private void Stroke(IList<Vector2> points, float thickness, int channel, bool closed, Vector2 offset, float strength)
        {
            int count = closed ? points.Count : points.Count - 1;
            float wobble = 0f;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = points[i] + offset;
                Vector2 b = points[(i + 1) % points.Count] + offset;
                float length = Vector2.Distance(a, b);
                int steps = Mathf.Max(1, Mathf.CeilToInt(length / Mathf.Max(1f, thickness * 0.3f)));
                Vector2 normal = length > 0.001f ? new Vector2(-(b - a).y, (b - a).x) / length : Vector2.zero;
                for (int s = 0; s <= steps; s++)
                {
                    wobble = Mathf.Clamp(wobble + Range(-0.35f, 0.35f), -1.8f, 1.8f);
                    Vector2 p = Vector2.Lerp(a, b, s / (float)steps) + normal * wobble;
                    float r = thickness * 0.5f * Range(0.8f, 1.15f);
                    Stamp(p, r, channel, strength);
                }
            }
        }

        private void Stamp(Vector2 center, float radius, int channel, float strength)
        {
            float[] data = channels[channel];
            int minX = Mathf.Max(0, Mathf.FloorToInt(center.x - radius - 1f));
            int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(center.x + radius + 1f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(center.y - radius - 1f));
            int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(center.y + radius + 1f));
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                    float v = Mathf.Clamp01(radius - d + 0.5f) * strength;
                    int index = y * width + x;
                    if (v > data[index])
                        data[index] = v;
                }
            }
        }

        internal void DrawShape(Shape shape, Vector2 center, float radius, int channel)
        {
            var points = new List<Vector2>();
            switch (shape)
            {
                case Shape.Circle:
                    for (int i = 0; i < 48; i++)
                    {
                        float angle = i / 48f * Mathf.PI * 2f;
                        points.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius * 0.92f);
                    }
                    break;
                case Shape.Triangle:
                    points.Add(center + new Vector2(0f, 1f) * radius);
                    points.Add(center + new Vector2(0.95f, -0.75f) * radius);
                    points.Add(center + new Vector2(-0.95f, -0.75f) * radius);
                    break;
                case Shape.Square:
                    points.Add(center + new Vector2(-0.8f, 0.8f) * radius);
                    points.Add(center + new Vector2(0.8f, 0.8f) * radius);
                    points.Add(center + new Vector2(0.8f, -0.8f) * radius);
                    points.Add(center + new Vector2(-0.8f, -0.8f) * radius);
                    break;
                case Shape.Star:
                    for (int i = 0; i < 10; i++)
                    {
                        float angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
                        float r = i % 2 == 0 ? 1f : 0.42f;
                        points.Add(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius * r);
                    }
                    break;
                default:
                    points.Add(center + new Vector2(0f, 1f) * radius);
                    points.Add(center + new Vector2(0.75f, 0f) * radius);
                    points.Add(center + new Vector2(0f, -1f) * radius);
                    points.Add(center + new Vector2(-0.75f, 0f) * radius);
                    break;
            }

            // 꼭짓점을 조금씩 흔들어 손으로 판 느낌을 냅니다.
            for (int i = 0; i < points.Count; i++)
                points[i] += new Vector2(Range(-2f, 2f), Range(-2f, 2f));
            Polyline(points, 10f, channel, true);
        }

        /// <summary>숫자를 그립니다. 글자 상자는 가로 -0.5~0.5, 세로 -1~1이고 halfHeight(px)로 키웁니다.</summary>
        internal void DrawDigit(int digit, Vector2 center, float halfHeight, int channel)
        {
            foreach (Vector2[] stroke in DigitStrokes(digit))
            {
                var points = new Vector2[stroke.Length];
                for (int i = 0; i < stroke.Length; i++)
                    points[i] = center + stroke[i] * halfHeight + new Vector2(Range(-1.5f, 1.5f), Range(-1.5f, 1.5f));
                Polyline(points, 11f, channel, false);
            }
        }

        private static IEnumerable<Vector2[]> DigitStrokes(int digit)
        {
            switch (digit)
            {
                case 1:
                    yield return P(-0.15f, 0.7f, 0.05f, 1f, 0.05f, -1f);
                    yield return P(-0.25f, -1f, 0.35f, -1f);
                    break;
                case 2:
                    yield return P(-0.45f, 0.55f, -0.3f, 0.9f, 0f, 1f, 0.3f, 0.9f, 0.45f, 0.55f, 0.35f, 0.2f, -0.45f, -1f, 0.5f, -1f);
                    break;
                case 3:
                    yield return Arc(0f, 0.5f, 0.42f, 0.5f, 150f, -90f);
                    yield return Arc(0f, -0.48f, 0.48f, 0.52f, 90f, -150f);
                    break;
                case 4:
                    yield return P(0.2f, -1f, 0.2f, 1f, -0.5f, -0.35f, 0.5f, -0.35f);
                    break;
                case 5:
                    yield return P(0.45f, 1f, -0.35f, 1f, -0.4f, 0.15f, 0.1f, 0.3f, 0.45f, 0f, 0.45f, -0.6f, 0.1f, -1f, -0.45f, -0.85f);
                    break;
                case 7:
                    yield return P(-0.45f, 1f, 0.5f, 1f, -0.1f, -1f);
                    break;
                case 8:
                    yield return Arc(0f, 0.5f, 0.36f, 0.48f, 90f, 450f);
                    yield return Arc(0f, -0.48f, 0.45f, 0.52f, 90f, 450f);
                    break;
                case 6:
                    yield return P(0.4f, 0.9f, 0f, 1f, -0.4f, 0.6f, -0.45f, -0.4f);
                    yield return Arc(0f, -0.45f, 0.45f, 0.55f, 180f, 540f);
                    break;
                case 9:
                    yield return Arc(0f, 0.45f, 0.45f, 0.55f, 0f, 360f);
                    yield return P(0.45f, 0.45f, 0.4f, -0.6f, 0f, -1f, -0.4f, -0.9f);
                    break;
                default:
                    yield return Arc(0f, 0f, 0.48f, 1f, 90f, 450f);
                    break;
            }
        }

        private static Vector2[] P(params float[] xy)
        {
            var result = new Vector2[xy.Length / 2];
            for (int i = 0; i < result.Length; i++)
                result[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return result;
        }

        private static Vector2[] Arc(float cx, float cy, float rx, float ry, float fromDegrees, float toDegrees)
        {
            const int steps = 24;
            var result = new Vector2[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.Lerp(fromDegrees, toDegrees, i / (float)steps) * Mathf.Deg2Rad;
                result[i] = new Vector2(cx + Mathf.Cos(angle) * rx, cy + Mathf.Sin(angle) * ry);
            }

            return result;
        }

        internal Texture2D ToTexture(string textureName)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = textureName,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
            var pixels = new Color32[width * height];
            float[] shape = channels[ShapeChannel];
            float[] number = channels[NumberChannel];
            for (int i = 0; i < pixels.Length; i++)
            {
                // 긁힌 자국이 고르지 않게 픽셀마다 조금씩 어둡게 합니다.
                float grain = 0.72f + 0.28f * (float)random.NextDouble();
                pixels[i] = new Color32((byte)(shape[i] * grain * 255f), (byte)(number[i] * grain * 255f), 0, 255);
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
