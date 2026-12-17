#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// 에디터 전용 자동 점검. Play 중에 메뉴 BURIED > 자동 점검에서 실행합니다(빌드에는 들어가지 않음).
/// 손을 실제로 움직이지 않고, 지금 씬의 실제 양철통·손가락 뼈로 한 프레임 안에 계산해 결과를 Console(Editor.log)에 남깁니다.
/// 결과 줄은 "[자동 점검]"으로 시작하고, 마지막 줄에 "결과: n개 중 m개 통과"가 나옵니다.
/// </summary>
public static class DevSelfTests
{
    private const string Tag = "[자동 점검]";
    private const float Step = 0.005f;
    private const float SearchStart = 0.6f;

    private static readonly StringBuilder Report = new StringBuilder();
    private static int passed;
    private static int total;

    /// <summary>2단계: 손·든 물체가 양철통을 통과하지 않는지 점검합니다.</summary>
    public static void RunTinCanBlockTests()
    {
        Report.Clear();
        passed = 0;
        total = 0;
        Report.AppendLine($"{Tag} 양철통 막기 점검 시작 (프레임 {Time.frameCount})");

        if (!Application.isPlaying)
        {
            Finish("Play 중이 아니라 점검하지 않았습니다. Play를 누른 뒤 다시 실행하세요.");
            return;
        }

        TinCanBlocker blocker = Object.FindFirstObjectByType<TinCanBlocker>();
        PcSimulatorHandControls hands = Object.FindFirstObjectByType<PcSimulatorHandControls>(FindObjectsInactive.Include);
        Check(blocker != null && blocker.BodyTransform != null, "양철통 장애물(TinCanBlocker)이 붙어 있음",
            blocker != null ? "몸체 등록됨" : "TinCanBlocker 없음");
        Check(HandBlockers.ActiveVolumeCount >= 2, "켜진 장애물 상자 2개 이상", $"{HandBlockers.ActiveVolumeCount}개");
        if (blocker == null || blocker.BodyTransform == null || hands == null)
        {
            Finish(hands == null ? "PcSimulatorHandControls(손목 정보)를 찾지 못했습니다." : "양철통이 없어 나머지 점검을 건너뜁니다.");
            return;
        }

        Transform body = blocker.BodyTransform;
        Vector3 center = body.TransformPoint(blocker.BodyCenter);
        Report.AppendLine($"{Tag} 참고 — 통 가운데={center:F3}, 왼손목={(hands.LeftHandPoseAnchor != null ? hands.LeftHandPoseAnchor.position.ToString("F3") : "-")}, 오른손목={(hands.RightHandPoseAnchor != null ? hands.RightHandPoseAnchor.position.ToString("F3") : "-")}");
        // 몸체 로컬 z가 위쪽(모델이 X축 -90도 회전), x·y가 옆면입니다.
        var directions = new List<(string name, Vector3 dir)>
        {
            ("옆(+x)", body.TransformDirection(Vector3.right).normalized),
            ("옆(-x)", body.TransformDirection(Vector3.left).normalized),
            ("옆(+y)", body.TransformDirection(Vector3.up).normalized),
            ("옆(-y)", body.TransformDirection(Vector3.down).normalized),
            ("아래", body.TransformDirection(Vector3.back).normalized),
        };

        foreach (bool right in new[] { true, false })
        {
            Transform wrist = right ? hands.RightHandPoseAnchor : hands.LeftHandPoseAnchor;
            string handName = right ? "오른손" : "왼손";
            if (wrist == null)
            {
                Check(false, $"{handName} 손목 찾기", "없음");
                continue;
            }

            int bones = HandBlockers.BoneCount(wrist, right);
            Check(bones >= 15, $"{handName} 손가락 뼈 찾기", $"{bones}개");

            // 실제로 든 물체가 있으면 잠시 빼고 빈손으로 점검합니다(끝나면 되돌림).
            bool hadHeld = HandBlockers.TryGetHeld(wrist, out Collider[] realHeld);
            HandBlockers.ClearHeld(wrist);
            try
            {
                foreach ((string name, Vector3 dir) in directions)
                    TestApproach(wrist, right, $"{handName} 빈손 {name}", center, dir);

                TestHeldBox(wrist, right, handName, center, directions[0].dir, "라이터 크기(2×2×10cm)", new Vector3(0.02f, 0.02f, 0.10f));
                TestHeldBox(wrist, right, handName, center, directions[4].dir, "망치 크기(3×3×28cm)", new Vector3(0.03f, 0.03f, 0.28f));
                TestLockReach(wrist, right, handName, center);
            }
            finally
            {
                if (hadHeld)
                    HandBlockers.SetHeld(wrist, realHeld);
                else
                    HandBlockers.ClearHeld(wrist);
            }
        }

        Finish(null);
    }

    /// <summary>3단계: 통 흔들림을 시간을 앞당겨 계산해 점검합니다(한 프레임 안, 끝나면 제자리로 되돌림).</summary>
    public static void RunTinCanSwayTests()
    {
        Report.Clear();
        passed = 0;
        total = 0;
        Report.AppendLine($"{Tag} 양철통 흔들림 점검 시작 (프레임 {Time.frameCount})");
        if (!Application.isPlaying)
        {
            Finish("Play 중이 아니라 점검하지 않았습니다.");
            return;
        }

        TinCanSway sway = Object.FindFirstObjectByType<TinCanSway>();
        TinCanBlocker blocker = sway != null ? sway.GetComponent<TinCanBlocker>() : null;
        TinCanChain chain = sway != null ? sway.GetComponent<TinCanChain>() : null;
        Check(sway != null && sway.IsReady, "통 흔들림(TinCanSway)이 붙어 준비됨", sway != null ? "있음" : "없음");
        if (sway == null || !sway.IsReady || blocker == null || blocker.BodyTransform == null)
        {
            Finish("흔들림 컴포넌트나 몸체 정보가 없어 나머지를 건너뜁니다(Play 직후라면 한 프레임 뒤 다시 실행).");
            return;
        }

        Transform body = blocker.BodyTransform;
        Vector3 up = chain != null && chain.CoffinInterior != null ? chain.CoffinInterior.transform.up : Vector3.up;
        Vector3 center = body.TransformPoint(blocker.BodyCenter);
        float pivotAbove = Vector3.Dot(sway.Pivot - body.position, up);
        Check(pivotAbove > 0.03f && pivotAbove < 0.15f, "흔들림 축이 통 윗면 위(천장 판)에 있음", $"통 윗면 위 {Cm(pivotAbove)}");
        Check(sway.FitsInside(Vector3.zero), "제자리에서 관 벽·뚜껑 안에 있음", "");

        sway.GetState(out Vector3 savedTilt, out Vector3 savedVelocity);
        const float dt = 1f / 60f;
        try
        {
            var directions = new List<(string name, Vector3 dir)>
            {
                ("옆(+x)", body.TransformDirection(Vector3.right).normalized),
                ("옆(-x)", body.TransformDirection(Vector3.left).normalized),
                ("옆(+y)", body.TransformDirection(Vector3.up).normalized),
                ("옆(-y)", body.TransformDirection(Vector3.down).normalized),
            };
            Vector3 half = Vector3.Scale(blocker.BodySize * 0.5f, body.lossyScale);
            float reach = Mathf.Max(Mathf.Abs(half.x), Mathf.Abs(half.y));

            foreach ((string name, Vector3 dir) in directions)
            {
                // 손이 dir 쪽에서 1cm 겹쳐 0.5초 동안 누름 → 통이 손 반대쪽으로 기울고, 놓으면 1.5초 안에 잦아듦
                sway.SetState(Vector3.zero, Vector3.zero);
                Vector3 contact = center + dir * reach;
                Vector3 pushInto = -dir * 0.01f;
                bool alwaysInside = true;
                float maxSeen = 0f;
                for (int i = 0; i < 30; i++)
                {
                    sway.Step(dt, pushInto, contact);
                    alwaysInside &= sway.FitsInside(CurrentTilt(sway));
                    maxSeen = Mathf.Max(maxSeen, sway.CurrentAngle);
                }

                Vector3 moved = Quaternion.AngleAxis(sway.CurrentAngle, SafeAxis(sway)) * (center - sway.Pivot) + sway.Pivot - center;
                float away = Vector3.Dot(moved, -dir);
                bool nearWall = maxSeen < 0.5f; // 관 벽 쪽은 거의 못 기울어짐(정상)
                Check(nearWall || (away > 0f && maxSeen <= sway.MaxAngle + 0.01f),
                    $"{name}에서 1cm 누르면 손 반대쪽으로 기울어짐",
                    nearWall ? $"관 벽에 막혀 {maxSeen:F1}도(벽 쪽이라 정상)" : $"최대 {maxSeen:F1}도, 통 가운데 {Cm(away)} 밀림");

                for (int i = 0; i < Mathf.CeilToInt(sway.SettleTime / dt); i++)
                {
                    sway.Step(dt, Vector3.zero, Vector3.zero);
                    alwaysInside &= sway.FitsInside(CurrentTilt(sway));
                }

                Check(sway.CurrentAngle < Mathf.Max(1f, maxSeen * 0.15f), $"{name}: 놓으면 {sway.SettleTime:F1}초 안에 잦아듦", $"남은 기울기 {sway.CurrentAngle:F2}도");
                Check(alwaysInside, $"{name}: 흔들리는 동안 관 벽·뚜껑을 뚫지 않음", "");

                // 망치로 세게 친 것처럼 한 프레임 5cm 겹침 → 최대 각도 안, 관 안
                sway.SetState(Vector3.zero, Vector3.zero);
                sway.Step(dt, -dir * 0.05f, contact);
                float hitMax = 0f;
                bool hitInside = true;
                for (int i = 0; i < 60; i++)
                {
                    sway.Step(dt, Vector3.zero, Vector3.zero);
                    hitMax = Mathf.Max(hitMax, sway.CurrentAngle);
                    hitInside &= sway.FitsInside(CurrentTilt(sway));
                }

                Check(hitMax <= sway.MaxAngle + 0.01f && hitInside, $"{name}: 세게 쳐도 최대 각도 안·관 안", $"최대 {hitMax:F1}도");
            }
        }
        finally
        {
            sway.SetState(savedTilt, savedVelocity);
            sway.ApplyPose();
        }

        Finish(null);
    }

    /// <summary>step10: 소리·효과가 붙어 있고, 소리가 만들어지고, 스파크·부스러기가 실제로 뿌려지는지 점검합니다.</summary>
    public static void RunSoundFxTests()
    {
        Report.Clear();
        passed = 0;
        total = 0;
        Report.AppendLine($"{Tag} 소리·효과 점검 시작 (프레임 {Time.frameCount})");
        if (!Application.isPlaying)
        {
            Finish("Play 중이 아니라 점검하지 않았습니다.");
            return;
        }

        Check(BuriedFx.MaterialsAvailable, "효과 재질 3개가 Resources/BuriedFx에 있음(빌드에도 포함됨)", "");

        // 라이터
        LighterController lighter = Object.FindFirstObjectByType<LighterController>();
        LighterIgnitionFx lighterFx = lighter != null ? lighter.GetComponent<LighterIgnitionFx>() : null;
        Check(lighterFx != null, "라이터에 점화 연출(LighterIgnitionFx)이 붙음", lighter != null ? lighter.name : "라이터 없음");
        CheckClip(LighterIgnitionFx.GeneratedStrike, "라이터 '칙' 소리");
        CheckClip(LighterIgnitionFx.GeneratedIgnite, "라이터 '훅' 소리");
        CheckClip(LighterIgnitionFx.GeneratedBurn, "불 타는 소리(반복)");
        if (lighter != null)
            Check(lighter.IgnitionDuration > 0.1f && lighter.IgnitionDuration < 0.6f, "버튼을 누르고 불이 붙기까지 시간", $"{lighter.IgnitionDuration:F2}초");
        if (lighterFx != null)
        {
            Check(lighterFx.BurnSource != null && lighterFx.BurnSource.clip != null && lighterFx.BurnSource.loop,
                "불 타는 소리 AudioSource가 반복 재생으로 준비됨", "");
            lighterFx.PlayStrike(0);
            int sparkCount = lighterFx.Sparks != null ? lighterFx.Sparks.particleCount : 0;
            Check(sparkCount > 0, "부싯돌을 돌리면 스파크가 튐", $"{sparkCount}개");
            if (lighterFx.Sparks != null && sparkCount > 0)
            {
                var sparkParts = new ParticleSystem.Particle[sparkCount];
                int n = lighterFx.Sparks.GetParticles(sparkParts);
                float longest = 0f;
                for (int i = 0; i < n; i++)
                    longest = Mathf.Max(longest, sparkParts[i].startLifetime);
                Check(longest <= 0.12f, "스파크가 확 튀었다 바로 사라짐(0.12초 이내)", $"가장 긴 것 {longest:F2}초");
                lighterFx.Sparks.Clear();
            }
            if (lighterFx.Sparks != null)
                Check(lighterFx.Sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial != null, "스파크 재질 있음", "");
        }

        // 관 부스러기
        BreakableCoffin coffin = Object.FindFirstObjectByType<BreakableCoffin>();
        CoffinHitDebris debris = coffin != null ? coffin.GetComponent<CoffinHitDebris>() : null;
        Check(debris != null, "관에 부스러기 연출(CoffinHitDebris)이 붙음", coffin != null ? coffin.name : "관 없음");
        if (debris != null)
        {
            Check(coffin.SplintersPerHit == 0, "기존의 큰 물리 나무 조각은 꺼짐(가루 느낌)", $"{coffin.SplintersPerHit}개");
            debris.Burst(coffin.LidCenter, 40, 4, 5);
            int powder = debris.Powder != null ? debris.Powder.particleCount : 0;
            int slivers = debris.Slivers != null ? debris.Slivers.particleCount : 0;
            int dust = debris.Dust != null ? debris.Dust.particleCount : 0;
            Check(powder >= 40 && slivers >= 4 && dust >= 5, "타격하면 가루·잔조각·먼지가 뿌려짐", $"가루 {powder}개, 잔조각 {slivers}개, 먼지 {dust}개");

            if (debris.Powder != null)
            {
                var parts = new ParticleSystem.Particle[debris.Powder.particleCount];
                int n = debris.Powder.GetParticles(parts);
                float min = float.MaxValue, max = 0f, sum = 0f;
                for (int i = 0; i < n; i++)
                {
                    float size = parts[i].startSize;
                    min = Mathf.Min(min, size);
                    max = Mathf.Max(max, size);
                    sum += size;
                }

                float mean = n > 0 ? sum / n : 0f;
                Check(n > 0 && max <= 0.006f && max > min * 2f && mean < (debris.PowderSizeRange.x + debris.PowderSizeRange.y) * 0.5f,
                    "가루 알갱이가 작고 크기가 제각각(대부분 작음)", $"{Mm(min)}~{Mm(max)}, 평균 {Mm(mean)}");
                Check(debris.Powder.noise.enabled, "가루가 흩날림(노이즈)", $"세기 {debris.Powder.noise.strength.constant:F2}");
            }

            if (debris.FloorPlane != null && coffin.CoffinInterior != null)
            {
                float height = Vector3.Dot(coffin.LidCenter - debris.FloorPlane.position, coffin.CoffinInterior.transform.up);
                Check(height > 0.15f, "가루·조각이 떨어질 바닥 판이 뚜껑 아래(관 바닥)에 있음", $"뚜껑~바닥 {Cm(height)}");
            }

            if (debris.Slivers != null)
            {
                ParticleSystem.CollisionModule collision = debris.Slivers.collision;
                Check(collision.enabled && collision.planeCount > 0, "잔조각이 바닥 판과 부딪힘", $"판 {collision.planeCount}개");
                Check(debris.Slivers.GetComponent<ParticleSystemRenderer>().sharedMaterial != null, "잔조각 재질 있음", "");
                debris.Slivers.Clear();
            }

            debris.Powder?.Clear();
            debris.Dust?.Clear();
        }

        // 양철통
        TinCanClack clack = Object.FindFirstObjectByType<TinCanClack>();
        Check(clack != null && clack.IsConnected, "양철통 '탁' 소리가 흔들림(TinCanSway.Hit)에 연결됨",
            clack == null ? "TinCanClack 없음" : (clack.IsConnected ? "연결" : "흔들림 없음"));
        CheckClip(TinCanClack.Generated, "양철통 '탁' 소리");

        // 분위기 소리
        AmbientSoundscape ambient = Object.FindFirstObjectByType<AmbientSoundscape>();
        Check(ambient != null, "분위기 소리(AmbientSoundscape)가 붙음", "");
        CheckClip(AmbientSoundscape.GeneratedInhale, "들숨 소리");
        CheckClip(AmbientSoundscape.GeneratedExhale, "날숨 소리");
        CheckClip(AmbientSoundscape.GeneratedHeart, "심장 소리");
        if (ambient != null)
        {
            Check(ambient.BreathPeriod(1f) > ambient.BreathPeriod(0.1f), "산소가 줄면 숨이 빨라짐",
                $"산소 100% {ambient.BreathPeriod(1f):F1}초 → 10% {ambient.BreathPeriod(0.1f):F1}초");
            float bpm25 = ambient.HeartbeatBpm(0.25f);
            float bpm10 = ambient.HeartbeatBpm(0.1f);
            float th = ambient.HeartbeatThreshold;
            float bpmHi = ambient.HeartbeatBpm(th * 0.9f);
            float bpmLo = ambient.HeartbeatBpm(th * 0.3f);
            Check(ambient.HeartbeatBpm(th + 0.05f) <= 0f && bpmHi > 0f && bpmLo > bpmHi, "남은 산소가 기준 아래면 심장 소리, 줄수록 빨라짐",
                $"기준 {th * 100f:F0}%, 위 없음, {th * 90f:F0}% {bpmHi:F0}회/분, {th * 30f:F0}% {bpmLo:F0}회/분");
        }

        // 모든 새 소리가 설정 음량을 따르는지
        int ignoring = 0;
        int sources = 0;
        foreach (Component host in new Component[] { lighterFx, debris, clack, ambient })
        {
            if (host == null)
                continue;
            foreach (AudioSource s in host.GetComponents<AudioSource>())
            {
                sources++;
                if (s.ignoreListenerVolume)
                    ignoring++;
            }
        }

        Check(sources > 0 && ignoring == 0, "새 소리가 모두 설정 음량(AudioListener)을 따름", $"AudioSource {sources}개 중 무시 {ignoring}개");
        Finish(null);
    }

    /// <summary>9a: step13 관 나무 재질·맞은 자리 흠집·흙·뚜껑 처짐·판자 조각.</summary>
    public static void RunCoffinWoodTests()
    {
        Report.Clear();
        passed = 0;
        total = 0;
        Report.AppendLine($"{Tag} 관 재질·파괴 단계 점검 시작 (프레임 {Time.frameCount})");
        if (!Application.isPlaying)
        {
            Finish("Play 중이 아니라 점검하지 않았습니다. Play를 누른 뒤 다시 실행하세요.");
            return;
        }

        BreakableCoffin coffin = Object.FindFirstObjectByType<BreakableCoffin>();
        CoffinWoodFx wood = coffin != null ? coffin.GetComponent<CoffinWoodFx>() : null;
        Check(wood != null, "CoffinWoodFx가 관에 붙음", coffin != null ? coffin.name : "관 없음");
        if (wood == null)
        {
            Finish("CoffinWoodFx가 없어 나머지를 건너뜁니다.");
            return;
        }

        Material m = wood.WoodMaterial;
        Check(m != null, "나무 재질을 불러옴(Resources/BuriedFx/M_CoffinWood)", m != null ? m.shader.name : "없음");
        if (m != null)
        {
            Check(m.GetTexture("_BaseMap") != null && m.GetTexture("_BumpMap") != null && m.GetTexture("_SpecGlossMap") != null,
                "나무 재질에 색·요철·반사 세기 텍스처가 연결됨",
                $"{Name(m.GetTexture("_BaseMap"))}, {Name(m.GetTexture("_BumpMap"))}, {Name(m.GetTexture("_SpecGlossMap"))}");
            Check(m.IsKeywordEnabled("_NORMALMAP") && m.IsKeywordEnabled("_SPECGLOSSMAP"), "요철·반사 세기 맵이 켜져 있음(키워드)",
                string.Join(",", m.shaderKeywords));
        }

        Check(wood.SwappedRenderers >= 2, "관 본체와 뚜껑 안쪽 면이 새 나무 재질을 씀", $"렌더러 {wood.SwappedRenderers}개");

        Material dent = wood.DentMaterial;
        Check(dent != null && dent.IsKeywordEnabled("_ALPHATEST_ON") && dent.IsKeywordEnabled("_NORMALMAP") && CoffinWoodFx.DentVariants == 3, "맞은 자리 흠집 재질·그림 3가지 준비됨",
            dent != null ? $"{dent.shader.name}, 그림 {CoffinWoodFx.DentVariants}" : "재질 없음");

        ParticleSystem soil = wood.Soil;
        Check(soil != null && soil.collision.enabled && wood.SoilHitsFloor && soil.collision.GetPlane(0) != null, "흙 입자 준비됨(관 바닥 판에 부딪힘)",
            soil != null ? $"최대 {soil.main.maxParticles}개" : "없음");

        Check(coffin.HitsToBreak == 6, "6번 쳐야 부서짐", $"{coffin.HitsToBreak}번");
        float s3 = coffin.SagFor(3), s4 = coffin.SagFor(4), s5 = coffin.SagFor(5);
        Check(s3 <= 0f && s4 >= 0.005f && s4 <= 0.012f && s5 > s4 && s5 <= 0.025f, "4번째 타격부터 뚜껑이 1cm쯤씩 내려앉음",
            $"3회 {s3 * 100f:F1}cm, 4회 {s4 * 100f:F1}cm, 5회 {s5 * 100f:F1}cm");
        Check(coffin.UsesPlankPieces && coffin.LidPlankCount >= 3, "부서질 때 판자 조각(끝이 쪼개짐, 나뭇결·이음매 기준)",
            $"판자 {coffin.LidPlankCount}개");
        if (coffin.IsBroken)
            Check(coffin.LastPlankPieceCount > 0 && coffin.LastPlankPiecesAlongGrain, "부서진 판자 조각이 나뭇결 방향으로 길쭉함",
                $"조각 {coffin.LastPlankPieceCount}개, 결 방향 {(coffin.LastPlankPiecesAlongGrain ? "맞음" : "어긋남")}");

        CoffinOutsideFx outside = coffin.GetComponent<CoffinOutsideFx>();
        Check(outside != null && outside.OutsideReady, "부서진 뒤 보일 관 밖(밤의 묘지) 프리팹을 불러옴",
            outside == null ? "CoffinOutsideFx 없음" : (outside.OutsideReady ? outside.Outside.name : "프리팹 없음 — BURIED > 개발 씬 > 관 밖 묘지 프리팹 만들기"));
        Check(Mathf.Abs(coffin.EscapeDelay - 3f) < 0.01f, "부서진 뒤 3초 동안 관 밖을 보여 주고 탈출 엔딩", $"{coffin.EscapeDelay:F1}초");
        if (coffin.IsBroken && outside != null)
            Check(outside.OutsideShown && RenderSettings.skybox != null && RenderSettings.skybox.name.Contains("NightSky"), "부서진 뒤 관 밖과 밤하늘이 켜짐",
                $"관 밖 {(outside.OutsideShown ? "켜짐" : "꺼짐")}, 하늘 {(RenderSettings.skybox != null ? RenderSettings.skybox.name : "없음")}");

        Report.AppendLine($"{Tag} 참고 — 소리 파일: 삐걱 {(wood.HasCreakSound ? "있음" : "없음(소리 없이)")}, 흙 흐르는 소리 {(wood.HasTrickleSound ? "있음" : "없음(소리 없이)")}.");

        if (coffin.HitCount > 0 && !coffin.IsBroken)
        {
            int expectedTrickle = Mathf.Max(0, coffin.HitCount - 1);
            Check(wood.DentCount == coffin.HitCount, "친 횟수만큼 흠집이 생김", $"타격 {coffin.HitCount}, 흠집 {wood.DentCount}");
            Check(wood.TricklePoints == expectedTrickle, "2번째 타격부터 흙이 흘러내리는 자리가 생김", $"{wood.TricklePoints}곳(기대 {expectedTrickle})");
            Check(Mathf.Abs(coffin.CurrentSag - coffin.SagFor(coffin.HitCount)) < 0.002f, "지금 처짐이 타격 횟수와 맞음",
                $"{coffin.CurrentSag * 100f:F1}cm");
            Check(soil != null && (coffin.HitCount < 2 || soil.particleCount > 0), "흙 입자가 실제로 떨어지는 중", soil != null ? $"{soil.particleCount}개" : "없음");

            // 금 표현(step13 수정): 나뭇결 방향 갈라짐, 가로 금은 이음매에서 멈춤, 칠수록 벌어짐, 빛은 새지 않음
            Check(!coffin.HasCrackLight, "금 사이로 빛이 새지 않음(땅속이라 어두운 틈)", coffin.HasCrackLight ? "점광원 있음" : "없음");
            Check(coffin.GrainCrackCount >= 1 && coffin.MaxGrainCrackAngle < 15f, "금이 나뭇결을 따라 쪼개짐",
                $"결 방향 {coffin.GrainCrackCount}개, 가장 많이 기운 금 {coffin.MaxGrainCrackAngle:F0}도, 가장 긴 금 {coffin.LongestGrainCrack * 100f:F0}cm");
            Check(coffin.GrainFromTexture, "나뭇결 방향·판자 이음매를 뚜껑 텍스처에서 읽음",
                $"결 방향과 관 길이 방향 사이 {Vector3.Angle(coffin.GrainDirection, coffin.CoffinInterior.transform.forward):F0}도");
            Check(coffin.CrossCracksStayInPlank, "가로 금이 판자 이음매를 넘지 않음", $"가로 금 {coffin.CrossCrackCount}개");
            Check(coffin.WidestGap >= coffin.ExpectedWidestGap - 0.0001f, "칠수록 틈이 벌어짐",
                $"가장 넓은 틈 {coffin.WidestGap * 1000f:F1}mm(기대 {coffin.ExpectedWidestGap * 1000f:F1}mm 이상)");
            if (coffin.HitCount >= 2)
                Check(coffin.LiftedSplinterCount > 0, "두 번째 타격부터 틈 가장자리 나무 가시가 들뜸", $"{coffin.LiftedSplinterCount}개");
        }
        else
        {
            Report.AppendLine($"{Tag} 참고 — 아직 치지 않았거나 이미 부서져 실시간 항목은 건너뜀(9c로 친 뒤 다시 실행).");
        }

        Finish(null);
    }

    private static string Name(Object o) => o != null ? o.name : "없음";

    /// <summary>9e: 마지막으로 친 자리 아래에 시험 조명을 켜고(PC는 시점도 그쪽으로) 금을 가까이 봅니다. 다시 실행하면 끕니다.</summary>
    public static void ToggleCrackInspectLight()
    {
        GameObject existing = GameObject.Find("DevCrackInspectLight");
        if (existing != null)
        {
            Object.Destroy(existing);
            Debug.Log($"{Tag} 금 가까이 보기 — 시험 조명 끔");
            return;
        }

        BreakableCoffin coffin = Object.FindFirstObjectByType<BreakableCoffin>();
        if (coffin == null || coffin.HitCount == 0 || coffin.IsBroken)
        {
            Debug.Log($"{Tag} 금 가까이 보기 — 먼저 9c로 관을 친 뒤 실행하세요(부서지기 전).");
            return;
        }

        Vector3 target = coffin.LastHitLidPoint;
        var go = new GameObject("DevCrackInspectLight");
        go.transform.position = target - coffin.UpDirection * 0.16f;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 0.55f;
        light.intensity = 1.3f;
        light.color = new Color(1f, 0.78f, 0.5f);
        light.shadows = LightShadows.None;

        PcSimulatorHandControls hands = Object.FindFirstObjectByType<PcSimulatorHandControls>();
        if (hands != null && hands.isActiveAndEnabled)
            hands.DevLookAt(target);
        Debug.Log($"{Tag} 금 가까이 보기 — 시험 조명 켬(마지막 타격 자리 {target:F2}), 금 {coffin.CrackCount}개(결 방향 {coffin.GrainCrackCount}, 가로 {coffin.CrossCrackCount}), 가장 넓은 틈 {coffin.WidestGap * 1000f:F1}mm. 다시 실행하면 끕니다.");
    }

    // ───────────── 0. 전체 한 판 ─────────────

    private static readonly List<string> FullRunLines = new List<string>();
    private static int fullPassed;
    private static int fullTotal;
    private static bool fullRunning;

    /// <summary>
    /// 0: 타이틀 → 시작·깨어남 → 라이터 → 단서·자물쇠 → 망치 → 관 6번 → 밤의 묘지 → 탈출 → 타이틀 복귀까지 한 판을 자동으로 돌리며
    /// 기존 점검(1·2·3·5·7·9·9a·9d·9f)을 알맞은 때에 실행하고, 마지막에 단계별 결과를 한 번에 남깁니다(약 1분).
    /// 손 조작 없이 개발용 기능(시험 켜기, 자물쇠 풀기, 망치 없이 치기)을 씁니다.
    /// </summary>
    public static void RunFullPlaythrough()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning($"{Tag} 전체 한 판 — Play 중이 아닙니다.");
            return;
        }
        if (fullRunning)
        {
            Debug.LogWarning($"{Tag} 전체 한 판 — 이미 진행 중입니다.");
            return;
        }

        DevRunHost host = DevRunHost.Create("전체 한 판 점검 (실행 중)");
        host.StartCoroutine(FullPlaythrough(host));
    }

    private static void Stage(string name, System.Action test)
    {
        try
        {
            test();
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            Check(false, $"{name} 점검 중 예외", e.GetType().Name);
        }

        FullRunLines.Add($"{(passed == total && total > 0 ? "통과" : "확인 필요")} — {name}: {passed}/{total}");
        fullPassed += passed;
        fullTotal += total;
    }

    private static void FullCheck(bool ok, string what, string detail)
    {
        FullRunLines.Add($"{(ok ? "통과" : "실패")} — {what}{(string.IsNullOrEmpty(detail) ? "" : $" ({detail})")}");
        fullTotal++;
        if (ok)
            fullPassed++;
        Debug.Log($"{Tag} 전체 한 판 — {(ok ? "통과" : "실패")}: {what} {detail}");
    }

    private static System.Collections.IEnumerator FullPlaythrough(DevRunHost host)
    {
        fullRunning = true;
        FullRunLines.Clear();
        fullPassed = 0;
        fullTotal = 0;
        float started = Time.realtimeSinceStartup;
        Debug.Log($"{Tag} 전체 한 판 점검 시작 (프레임 {Time.frameCount}) — 약 1분, 끝날 때까지 다른 메뉴를 누르지 마세요.");

        // 1) 타이틀
        GameFlowManager flow = Object.FindFirstObjectByType<GameFlowManager>();
        FullCheck(flow != null && flow.State == GameFlowManager.GameState.Title, "시작하면 타이틀 화면", flow != null ? flow.State.ToString() : "GameFlowManager 없음");
        if (flow == null)
        {
            yield return FinishFull(host, started);
            yield break;
        }

        Stage("1 양철통 막기", RunTinCanBlockTests);
        Stage("2 양철통 흔들림", RunTinCanSwayTests);
        Stage("3 소리·효과", RunSoundFxTests);
        Stage("5 제한 시간", RunTimeLimitTests);
        Stage("7 소리 파일", RunSoundFileTests);

        // 2) 시작 → 깨어남 → 플레이(라이터 시험 켜기)
        flow.DevStartAndLight(true);
        float limit = Time.time + 25f;
        while (flow != null && flow.State != GameFlowManager.GameState.Playing && Time.time < limit)
            yield return null;
        FullCheck(flow != null && flow.State == GameFlowManager.GameState.Playing, "게임 시작 → 눈 뜨기 → 플레이", flow != null ? flow.State.ToString() : "없음");
        yield return new WaitForSeconds(3f); // 먼지가 생기고 시점이 자리 잡을 시간

        Stage("9d 누운 시점·불 소리", RunLyingViewTests);
        Stage("9 불빛·불꽃", RunFlameTests);
        Stage("9f 공기·성능", RunAtmosphereAndPerformanceTests);

        // 3) 단서·자물쇠 → 망치
        CombinationLockPuzzle lockPuzzle = Object.FindFirstObjectByType<CombinationLockPuzzle>();
        HammerObjective hammer = Object.FindFirstObjectByType<HammerObjective>(FindObjectsInactive.Include);
        if (lockPuzzle != null)
        {
            string clue = lockPuzzle.DevClueCode;
            FullCheck(clue.Length == 3 && clue == lockPuzzle.DevAnswer, "관 안 단서 번호 = 자물쇠 정답", $"단서 {clue}, 정답 {lockPuzzle.DevAnswer}");
            lockPuzzle.DevSolve();
            limit = Time.time + 12f;
            while (hammer != null && !hammer.IsAvailable && Time.time < limit)
                yield return null;
            FullCheck(lockPuzzle.IsUnlocked, "자물쇠가 풀림", "");
            FullCheck(hammer != null && hammer.IsAvailable, "양철통이 열리고 망치가 나옴", hammer != null ? "" : "HammerObjective 없음");
        }
        else
        {
            FullCheck(false, "자물쇠(CombinationLockPuzzle)가 있음", "없음");
        }

        // 4) 관 치기(망치 없이) → 처짐·금 → 부서짐
        BreakableCoffin coffin = Object.FindFirstObjectByType<BreakableCoffin>();
        if (coffin != null)
        {
            for (int i = 0; i < coffin.HitsToBreak - 1 && !coffin.IsBroken; i++)
            {
                coffin.DevHitOnce();
                yield return new WaitForSeconds(0.6f);
            }
            Stage("9a 관 재질·파괴 단계(부서지기 직전)", RunCoffinWoodTests);

            coffin.DevHitOnce();
            yield return new WaitForSeconds(1f);
            CoffinOutsideFx outside = coffin.GetComponent<CoffinOutsideFx>();
            FullCheck(coffin.IsBroken, $"{coffin.HitsToBreak}번째 타격에 관이 부서짐", $"타격 {coffin.HitCount}");
            FullCheck(outside != null && outside.OutsideShown, "부서진 뒤 밤의 묘지가 보임", "");
            FullCheck(coffin.LastPlankPieceCount > 0 && coffin.LastPlankPiecesAlongGrain, "판자 조각이 나뭇결 방향으로 튐", $"{coffin.LastPlankPieceCount}개");

            limit = Time.time + coffin.EscapeDelay + 3f;
            while (flow != null && flow.State != GameFlowManager.GameState.Escaped && Time.time < limit)
                yield return null;
            FullCheck(flow != null && flow.State == GameFlowManager.GameState.Escaped, "몇 초 뒤 탈출 성공으로 넘어감", flow != null ? flow.State.ToString() : "없음");
        }
        else
        {
            FullCheck(false, "관(BreakableCoffin)이 있음", "없음");
        }

        // 5) 탈출 문구 → 저절로 타이틀로(씬을 다시 불러옴)
        GameFlowManager oldFlow = flow;
        limit = Time.time + 40f;
        GameFlowManager newFlow = null;
        while (Time.time < limit)
        {
            newFlow = Object.FindFirstObjectByType<GameFlowManager>();
            if (newFlow != null && newFlow != oldFlow && newFlow.State == GameFlowManager.GameState.Title)
                break;
            yield return null;
        }
        FullCheck(newFlow != null && newFlow != oldFlow && newFlow.State == GameFlowManager.GameState.Title, "탈출 뒤 저절로 타이틀로 돌아옴",
            newFlow != null ? newFlow.State.ToString() : "없음");
        yield return new WaitForSeconds(1f);
        FullCheck(AudioListener.volume > 0f, "타이틀로 돌아오면 소리가 다시 켜짐", $"{AudioListener.volume * 100f:F0}%");
        LighterController.DevIgnoreHeld = false;

        yield return FinishFull(host, started);
    }

    private static System.Collections.IEnumerator FinishFull(DevRunHost host, float started)
    {
        var text = new StringBuilder();
        text.AppendLine($"{Tag} 전체 한 판 점검 결과 ({Time.realtimeSinceStartup - started:F0}초)");
        foreach (string line in FullRunLines)
            text.AppendLine($"{Tag}   {line}");
        text.AppendLine($"{Tag} 전체 결과: {fullTotal}개 중 {fullPassed}개 통과");
        if (fullPassed == fullTotal && fullTotal > 0)
            Debug.Log(text.ToString());
        else
            Debug.LogWarning(text.ToString());
        fullRunning = false;
        yield return null;
        if (host != null)
            Object.Destroy(host.gameObject);
    }

    /// <summary>9f: step14 공기(불빛 근처 먼지, 화면 가장자리 어둡게)와 성능(조명·그림자·입자·남은 조각) 점검.</summary>
    public static void RunAtmosphereAndPerformanceTests()
    {
        Report.Clear();
        passed = 0;
        total = 0;
        Report.AppendLine($"{Tag} 공기·성능 점검 시작 (프레임 {Time.frameCount})");
        if (!Application.isPlaying)
        {
            Finish("Play 중이 아니라 점검하지 않았습니다. Play를 누른 뒤 다시 실행하세요.");
            return;
        }

        // 공기: 먼지
        LighterController lighter = Object.FindFirstObjectByType<LighterController>();
        LighterDustFx dust = lighter != null ? lighter.GetComponent<LighterDustFx>() : null;
        Check(dust != null && dust.isActiveAndEnabled, "라이터에 불빛 근처 먼지(LighterDustFx)가 붙음", lighter != null ? lighter.name : "라이터 없음");
        if (dust != null)
        {
            Check(dust.DustCount <= dust.MaxDust, "먼지 수가 상한 이하", $"{dust.DustCount}/{dust.MaxDust}개");
            if (lighter.IsLit)
                Check(dust.DustCount > 0, "불이 켜져 있으면 먼지가 떠다님", $"{dust.DustCount}개");
            else
                Report.AppendLine($"{Tag} 참고 — 라이터가 꺼져 있어 먼지는 보이지 않음(9b로 켜고 3초 뒤 다시 실행하면 확인).");
        }

        // 공기: 화면 가장자리
        ViewVignette vignette = Object.FindFirstObjectByType<ViewVignette>();
        Check(vignette != null, "평소 화면 가장자리 어둡게(ViewVignette, 후처리 아님)가 붙음", vignette != null ? $"모서리 {vignette.CornerDarkness:F2}" : "없음");
        GameFlowManager flow = Object.FindFirstObjectByType<GameFlowManager>();
        if (vignette != null && flow != null && flow.State == GameFlowManager.GameState.Playing)
            Check(vignette.Visibility > 0.9f, "플레이 중에는 가장자리 어둡게가 보임", $"{vignette.Visibility:F2}");

        // 필름 질감은 넣지 않음(사용자 결정)
        int grain = 0;
        foreach (UnityEngine.Rendering.Volume v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
        {
            UnityEngine.Rendering.VolumeProfile profile = v.sharedProfile;
            if (v.isActiveAndEnabled && profile != null && profile.TryGet(out UnityEngine.Rendering.Universal.FilmGrain fg) && fg.active && fg.intensity.value > 0f)
                grain++;
        }
        Check(grain == 0, "필름 질감 없음", $"켜진 FilmGrain {grain}개");

        // 성능: 조명
        int lights = 0, shadowLights = 0;
        var lightNames = new List<string>();
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (!l.isActiveAndEnabled || l.intensity <= 0f)
                continue;
            lights++;
            lightNames.Add(l.name);
            if (l.shadows != LightShadows.None)
                shadowLights++;
        }
        string pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name : "없음";
        Check(lights <= 6, "켜진 조명 6개 이하", $"{lights}개: {string.Join(", ", lightNames)}");
        bool mobile = pipeline.Contains("Mobile");
        Check(mobile ? shadowLights == 0 : shadowLights <= 1, "그림자 켜진 조명: PC 설정 1개 이하, Quest(Mobile) 설정 0개",
            $"{shadowLights}개, 지금 설정 {pipeline}");

        // 성능: 입자·렌더러
        int systems = 0, particles = 0;
        foreach (ParticleSystem ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
        {
            if (!ps.gameObject.activeInHierarchy)
                continue;
            systems++;
            particles += ps.particleCount;
        }
        Check(particles <= 600, "지금 떠 있는 입자 600개 이하", $"입자 {particles}개(시스템 {systems}개)");
        int renderers = 0;
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if (r.enabled && r.gameObject.activeInHierarchy)
                renderers++;
        Report.AppendLine($"{Tag} 참고 — 켜진 렌더러 {renderers}개, 지금 렌더 설정 {pipeline}, 화면 {Screen.width}×{Screen.height}, 최근 프레임 {Time.unscaledDeltaTime * 1000f:F1}ms.");

        // 성능: 부서진 뒤 남는 조각(몇 초 뒤 사라져야 함)
        int leftovers = 0;
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.parent == null && (t.name == "LidPlank" || t.name == "LidPiece" || t.name == "Splinter"))
                leftovers++;
        BreakableCoffin coffin = Object.FindFirstObjectByType<BreakableCoffin>();
        Report.AppendLine($"{Tag} 참고 — 지금 남은 판자·나무 조각 {leftovers}개{(coffin != null && coffin.IsBroken ? "(부서진 직후면 4초 뒤 0이어야 함)" : "")}.");

        Finish(null);
    }

    /// <summary>9d: step13·16 — 누운 시점(시작하면 관 위쪽, 화면 아래쪽에 양철통 윗부분)과 불 타는 소리 크기.</summary>
    public static void RunLyingViewTests()
    {
        Report.Clear();
        passed = 0;
        total = 0;
        Report.AppendLine($"{Tag} 누운 시점·불 소리 점검 시작 (프레임 {Time.frameCount})");
        if (!Application.isPlaying)
        {
            Finish("Play 중이 아니라 점검하지 않았습니다. Play를 누른 뒤 다시 실행하세요.");
            return;
        }

        LighterController lighter = Object.FindFirstObjectByType<LighterController>();
        LighterIgnitionFx ignition = lighter != null ? lighter.GetComponent<LighterIgnitionFx>() : null;
        Check(ignition != null && Mathf.Abs(ignition.CutBurnVolume - 0.15f) < 0.001f, "불 타는 소리 크기가 절반(0.3 → 0.15)",
            ignition != null ? $"{ignition.CutBurnVolume:F2}" : "LighterIgnitionFx 없음");

        BreakableCoffin coffin = Object.FindFirstObjectByType<BreakableCoffin>();
        Vector3 up = coffin != null && coffin.CoffinInterior != null ? coffin.CoffinInterior.transform.up : Vector3.up;
        PcSimulatorHandControls hands = Object.FindFirstObjectByType<PcSimulatorHandControls>(FindObjectsInactive.Include);
        Camera cam = hands != null && hands.TrackingCamera != null ? hands.TrackingCamera : Camera.main;
        if (cam == null)
        {
            Finish("카메라를 찾지 못했습니다.");
            return;
        }

        float angleFromUp = Vector3.Angle(cam.transform.forward, up);
        bool xr = PcSimulatorHandControls.IsPhysicalXRDeviceActive();
        Report.AppendLine($"{Tag} 참고 — {(xr ? "VR(헤드셋·시뮬레이터)" : "PC(XR Device Simulator)")}, 시선과 관 위쪽 사이 {angleFromUp:F0}도(0이면 뚜껑 정면).");
        Transform pivotT = cam.transform.parent;
        Report.AppendLine($"{Tag} 참고 — 카메라 위치 {cam.transform.position:F2}, 정면 {cam.transform.forward:F2}, 카메라 로컬 회전 {cam.transform.localEulerAngles:F0}, " +
                          $"부모({(pivotT != null ? pivotT.name : "-")}) 로컬 회전 {(pivotT != null ? pivotT.localEulerAngles.ToString("F0") : "-")}");
        if (lighter != null && lighter.FlameLight != null)
            Report.AppendLine($"{Tag} 참고 — 라이터 불빛 {(lighter.FlameLight.enabled ? "켜짐" : "꺼짐")} 위치 {lighter.FlameLight.transform.position:F2}(눈에서 {Vector3.Distance(lighter.FlameLight.transform.position, cam.transform.position):F2}m), 세기 {lighter.FlameLight.intensity:F2}, 범위 {lighter.FlameLight.range:F2}");

        if (xr)
        {
            ControllerHandPoseBridge bridge = Object.FindFirstObjectByType<ControllerHandPoseBridge>();
            Check(bridge != null && bridge.HeadCalibrated, "헤드셋 시점 맞춤이 끝남", bridge != null ? (bridge.HeadCalibrated ? "맞춤" : "아직") : "ControllerHandPoseBridge 없음");
            if (bridge != null)
            {
                Check(bridge.LyingViewApplied, "누운 자세 적용(정면을 보면 관 위쪽)", bridge.LyingViewApplied ? "적용" : "안 함(실제로 누워서 보정했거나 설정 끔)");
                float below = bridge.TinTopBelowViewCenter;
                Check(!float.IsNaN(below) && below > 10f && below < 45f, "step16 정면을 보면 양철통 윗부분이 화면 아래쪽에 보임(윗면이 시선 중심보다 10~45도 아래)",
                    $"시선 높이 {bridge.LyingTilt:F0}도(90이면 뚜껑 정면), 양철통 윗면 {(float.IsNaN(below) ? "재지 못함" : $"{below:F0}도 아래")}");
            }
            // 헤드셋을 벗어 두면(책상 위) 시선이 아무 데나 향하므로 판정하지 않고 참고로만 남깁니다.
            Report.AppendLine($"{Tag} 참고 — 지금 헤드셋 시선과 관 위쪽 사이 {angleFromUp:F0}도(쓰고 정면을 보면 약 54도, 고개를 돌리면 바뀜).");
        }
        else
        {
            float half = hands != null ? hands.HalfVerticalFov : 30f;
            float below = hands != null ? hands.LyingTinTopBelowViewCenter : float.NaN;
            Check(hands != null && hands.isActiveAndEnabled && !float.IsNaN(below) && below > 5f && below < half - 3f,
                "step16 PC 시작 화면 아래쪽에 양철통 윗부분이 보임",
                hands != null ? $"시작 고개 {hands.LyingStartPitchApplied:F0}도(-90이면 뚜껑 정면), 양철통 윗면 {(float.IsNaN(below) ? "재지 못함" : $"{below:F0}도 아래")}(화면 아래 끝 {half:F0}도)" : "PcSimulatorHandControls 없음");
            Check(hands != null && Mathf.Abs(hands.CurrentPitch - hands.LyingStartPitchApplied) < 2f && hands.CurrentPitch < -10f,
                "지금 고개 각도가 시작 각도 그대로(관 위쪽을 봄, 마우스를 움직이지 않았을 때)",
                hands != null ? $"지금 {hands.CurrentPitch:F0}도, 시작 {hands.LyingStartPitchApplied:F0}도" : "-");
        }

        Finish(null);
    }

    /// <summary>9: step11 라이터 불빛·불꽃(일렁임, 움직임 반응, 남은 산소 불안정, 그림자, 연기, 셰이더 값).</summary>
    public static void RunFlameTests()
    {
        Report.Clear();
        passed = 0;
        total = 0;
        Report.AppendLine($"{Tag} 불빛·불꽃 점검 시작 (프레임 {Time.frameCount})");
        if (!Application.isPlaying)
        {
            Finish("Play 중이 아니라 점검하지 않았습니다. Play를 누른 뒤 다시 실행하세요.");
            return;
        }

        LighterController lighter = Object.FindFirstObjectByType<LighterController>();
        LighterFlameFx fx = lighter != null ? lighter.GetComponent<LighterFlameFx>() : null;
        Check(fx != null, "LighterFlameFx가 라이터에 붙음", lighter != null ? lighter.name : "라이터 없음");
        if (fx == null)
        {
            Finish("LighterFlameFx가 없어 나머지를 건너뜁니다.");
            return;
        }

        Check(lighter.FlameLight != null && lighter.FlameRenderer != null && lighter.FlamePivot != null, "불빛·불꽃 판·기준점을 찾음",
            $"불빛 {(lighter.FlameLight != null ? lighter.FlameLight.name : "없음")}, 판 {(lighter.FlameRenderer != null ? lighter.FlameRenderer.name : "없음")}");

        // 일렁임 범위
        float minN = 9f, maxN = -9f, minU = 9f, maxU = -9f;
        for (int i = 0; i < 400; i++)
        {
            float t = i * 0.1f;
            float n = fx.FlickerAt(t, 0f);
            float u = fx.FlickerAt(t, 1f);
            minN = Mathf.Min(minN, n); maxN = Mathf.Max(maxN, n);
            minU = Mathf.Min(minU, u); maxU = Mathf.Max(maxU, u);
        }

        Check(minN >= 0.9f && maxN <= 1.1f && maxN - minN > 0.03f, "평소 불빛 일렁임은 작게(±10% 안)", $"{minN:F2}~{maxN:F2}");
        Check(maxU - minU > (maxN - minN) * 2f && minU >= 0.6f, "불안정할 때 더 크게 일렁임", $"{minU:F2}~{maxU:F2}");

        // 움직임 반응
        Vector3 lean1 = fx.TargetLean(new Vector3(1f, 0f, 0f));
        Vector3 leanFast = fx.TargetLean(new Vector3(0f, 0f, 10f));
        Vector3 leanUp = fx.TargetLean(new Vector3(0f, 3f, 0f));
        Check(lean1.x < 0f && Mathf.Abs(lean1.magnitude - 0.012f) < 0.001f && leanFast.z < 0f && leanFast.magnitude <= 0.0201f && leanUp.magnitude < 1e-5f,
            "움직이면 불꽃 끝이 반대쪽으로 휨(최대 2cm, 위아래는 안 휨)",
            $"1m/s {lean1.magnitude * 100f:F1}cm, 10m/s {leanFast.magnitude * 100f:F1}cm, 위로 {leanUp.magnitude * 100f:F1}cm");
        float dimSlow = fx.TargetDim(0.3f);
        float dimFast = fx.TargetDim(3f);
        Check(dimSlow <= 0f && dimFast > 0.3f && dimFast < 0.6f, "빠르게 움직이면 잠깐 약해짐(천천히는 그대로)", $"0.3m/s {dimSlow:F2}, 3m/s {dimFast:F2}");

        // 남은 산소에 따른 불안정
        OxygenManager oxygen = Object.FindFirstObjectByType<OxygenManager>();
        if (oxygen != null)
        {
            float u100 = fx.UnsteadyFor(1f);
            float u30 = fx.UnsteadyFor(oxygen.FractionForLitSeconds(30f));
            float u10 = fx.UnsteadyFor(oxygen.FractionForLitSeconds(10f));
            float u1 = fx.UnsteadyFor(oxygen.FractionForLitSeconds(1f));
            Check(u100 <= 0f && u30 <= 0f && u10 > 0.1f && u10 < 0.9f && u1 >= 0.99f, "켜 둔 채 남은 20초부터 불꽃이 불안정해짐",
                $"가득 {u100:F2}, 30초 {u30:F2}, 10초 {u10:F2}, 1초 {u1:F2}");
        }

        float hNormal = fx.HeightFor(1f, 0f, 0f, 1f);
        float hUnsteady = fx.HeightFor(1f, 0f, 1f, 1f);
        float hDip = fx.HeightFor(1f, 0f, 1f, 0.4f);
        Check(Mathf.Abs(hNormal - 1f) < 0.001f && hUnsteady < 0.8f && hDip < hUnsteady, "불안정·깜빡임 때 불꽃이 작아짐",
            $"평소 {hNormal:F2}, 불안정 {hUnsteady:F2}, 깜빡임 {hDip:F2}");

        // 그림자
        if (LighterFlameFx.PipelineSupportsShadows)
            Check(fx.ShadowsEnabled, "불빛 그림자 켜짐(PC 설정)", fx.FlameLight != null ? fx.FlameLight.shadows.ToString() : "불빛 없음");
        else
            Check(!fx.ShadowsEnabled, "불빛 그림자 꺼짐(Quest 설정, 정상)", "그래픽 설정이 추가 불빛 그림자를 지원하지 않음");

        // 연기·셰이더
        ParticleSystemRenderer smokeRenderer = fx.Smoke != null ? fx.Smoke.GetComponent<ParticleSystemRenderer>() : null;
        Check(fx.Smoke != null && smokeRenderer != null && smokeRenderer.sharedMaterial != null, "작은 연기 입자 준비됨",
            fx.Smoke != null ? $"최대 {fx.Smoke.main.maxParticles}개" : "없음");
        Material flameMat = lighter.FlameRenderer != null ? lighter.FlameRenderer.sharedMaterial : null;
        Check(flameMat != null && flameMat.HasProperty("_Lean") && flameMat.HasProperty("_HeightMul") && flameMat.HasProperty("_Unsteady") && flameMat.HasProperty("_BaseColor"),
            "불꽃 셰이더가 새 값(휨·높이·불안정·파란 심지)을 가짐", flameMat != null ? flameMat.shader.name : "재질 없음");

        // 실제로 켜져 있을 때만
        if (lighter.IsLit)
        {
            Check(lighter.FlameLight != null && lighter.FlameLight.intensity > 0f && Mathf.Abs(fx.CurrentLightFactor - 1f) > 0.0001f,
                "켜진 불빛이 실제로 일렁이는 중", $"밝기 {lighter.FlameLight.intensity:F2}, 배수 {fx.CurrentLightFactor:F2}, 높이 {fx.CurrentHeightMul:F2}");
        }
        else
        {
            Report.AppendLine($"{Tag} 참고 — 라이터가 꺼져 있어 '실제로 일렁이는 중' 항목은 건너뜀(메뉴 9b로 켠 뒤 다시 실행).");
        }

        Finish(null);
    }

    /// <summary>7: 사용자가 고른 소리 파일 조각(Resources/BuriedSfx/Cut)이 상황별로 연결됐는지 점검합니다.</summary>
    public static void RunSoundFileTests()
    {
        Report.Clear();
        passed = 0;
        total = 0;
        Report.AppendLine($"{Tag} 소리 파일 조각 점검 시작 (프레임 {Time.frameCount})");
        if (!Application.isPlaying)
        {
            Finish("Play 중이 아니라 점검하지 않았습니다. Play를 누른 뒤 다시 실행하세요.");
            return;
        }

        Check(BuriedSfx.Count >= 50, "소리 조각을 불러옴(Resources/BuriedSfx/Cut)", $"{BuriedSfx.Count}개");
        string[] kinds = { "breath_calm", "breath_tense", "breath_effort", "breath_gasp", "breath_groan", "breath_relief",
            "lighter_strike", "fire_loop_strong", "fire_loop_weak", "hammer_hit" };
        var sb = new StringBuilder();
        bool allKinds = true;
        foreach (string kind in kinds)
        {
            int n = BuriedSfx.Group(kind).Length;
            sb.Append($"{kind} {n}, ");
            if (n == 0)
                allKinds = false;
        }

        Check(allKinds, "종류 10가지가 모두 있음", sb.ToString().TrimEnd(',', ' '));

        // 라이터
        LighterController lighter = Object.FindFirstObjectByType<LighterController>();
        LighterIgnitionFx fx = lighter != null ? lighter.GetComponent<LighterIgnitionFx>() : null;
        OxygenManager oxygen = Object.FindFirstObjectByType<OxygenManager>();
        if (lighter != null)
            Check(Mathf.Abs(lighter.IgnitionDuration - 0.4f) < 0.06f, "버튼을 누르고 약 0.4초 뒤 점화(두 번째 딸깍)", $"{lighter.IgnitionDuration:F2}초");
        Check(fx != null && fx.CutStrikeCount == 2, "칙 소리 = 점화 소리 파일의 딸깍 두 번", fx != null ? $"{fx.CutStrikeCount}개" : "없음");
        Check(fx != null && fx.UsesCutBurn && fx.WeakBurnSource != null && fx.WeakBurnSource.loop,
            "불 타는 소리 = 파일 조각(고르게 타는 불 + 약하게 일렁이는 불)", fx != null && fx.BurnSource.clip != null ? fx.BurnSource.clip.name : "없음");
        if (fx != null && oxygen != null)
        {
            float w100 = fx.WeakFlameWeight(1f);
            float w30 = fx.WeakFlameWeight(oxygen.FractionForLitSeconds(30f));
            float w10 = fx.WeakFlameWeight(oxygen.FractionForLitSeconds(10f));
            float w2 = fx.WeakFlameWeight(oxygen.FractionForLitSeconds(1.5f));
            Check(w100 <= 0f && w30 <= 0f && w10 > 0.1f && w10 < 0.9f && w2 >= 0.99f, "남은 20초부터 약한 불 소리로 넘어감",
                $"가득 {w100:F2}, 30초 {w30:F2}, 10초 {w10:F2}, 2초 {w2:F2}");
        }

        // 관 타격음
        BreakableCoffin coffin = Object.FindFirstObjectByType<BreakableCoffin>();
        CoffinHitDebris debris = coffin != null ? coffin.GetComponent<CoffinHitDebris>() : null;
        Check(debris != null && debris.HitClip != null && debris.HitSource != null, "망치 타격음 = 나무 타격 파일(맞은 자리에서 남)",
            debris != null && debris.HitClip != null ? $"{debris.HitClip.name} {debris.HitClip.length:F2}초" : "없음");

        // 숨소리
        AmbientSoundscape ambient = Object.FindFirstObjectByType<AmbientSoundscape>();
        Check(ambient != null && ambient.UsesCutBreaths, "숨소리 = 숨소리 파일 조각", ambient != null ? (ambient.UsesCutBreaths ? "사용" : "코드 소리") : "없음");
        if (ambient != null && oxygen != null)
        {
            var calm = ambient.MoodFor(1f, false);
            var tense = ambient.MoodFor(oxygen.FractionForLitSeconds(40f), false);
            var gasp = ambient.MoodFor(oxygen.FractionForLitSeconds(10f), false);
            var effort = ambient.MoodFor(1f, true);
            Check(calm == AmbientSoundscape.BreathMood.Calm && tense == AmbientSoundscape.BreathMood.Tense &&
                  gasp == AmbientSoundscape.BreathMood.Gasp && effort == AmbientSoundscape.BreathMood.Effort,
                "상황별 숨: 여유 calm → 60초 tense → 20초 gasp, 친 직후 effort", $"가득 {calm}, 40초 {tense}, 10초 {gasp}, 친 직후 {effort}");
        }

        // 크기: 조각이 지나치게 크지 않은지(최대 진폭)
        float loudest = 0f;
        string loudestName = "-";
        foreach (string kind in kinds)
        {
            foreach (AudioClip clip in BuriedSfx.Group(kind))
            {
                float peak = Peak(clip);
                if (peak > loudest)
                {
                    loudest = peak;
                    loudestName = clip.name;
                }
            }
        }

        Check(loudest > 0.05f && loudest <= 0.98f, "조각이 찢어지지 않는 크기(최대 진폭 0.98 이하)", $"{loudestName} {loudest:F2}");
        Finish(null);
    }

    private static float Peak(AudioClip clip)
    {
        if (clip == null || clip.loadType != AudioClipLoadType.DecompressOnLoad)
            return 0.5f; // 읽을 수 없는 설정이면 건너뜀(중간값)
        var data = new float[clip.samples * clip.channels];
        if (!clip.GetData(data, 0))
            return 0.5f;
        float max = 0f;
        foreach (float v in data)
            max = Mathf.Max(max, Mathf.Abs(v));
        return max;
    }

    /// <summary>5단계: 제한 시간 약 2분, 라이터 켜면 2배, 남은 20초부터 결핍 증상, 실패 문구.</summary>
    public static void RunTimeLimitTests()
    {
        Report.Clear();
        passed = 0;
        total = 0;
        Report.AppendLine($"{Tag} 제한 시간·탈출 실패 점검 시작 (프레임 {Time.frameCount})");
        if (!Application.isPlaying)
        {
            Finish("Play 중이 아니라 점검하지 않았습니다. Play를 누른 뒤 다시 실행하세요.");
            return;
        }

        OxygenManager oxygen = Object.FindFirstObjectByType<OxygenManager>();
        Check(oxygen != null, "산소(OxygenManager)가 있음", "");
        if (oxygen == null)
        {
            Finish("OxygenManager가 없어 나머지를 건너뜁니다.");
            return;
        }

        float full = oxygen.decayRate > 0f ? oxygen.maxOxygen / oxygen.decayRate : 0f;
        Check(oxygen.UsesTimeLimit && Mathf.Abs(full - 240f) < 1f, "라이터를 끈 채로 산소가 다 떨어지는 시간 약 4분", $"{full:F1}초");
        float extra = oxygen.LitExtraDrainPerSecond;
        float ratio = oxygen.decayRate > 0f ? (oxygen.decayRate + extra) / oxygen.decayRate : 0f;
        Check(Mathf.Abs(ratio - 2f) < 0.01f && Mathf.Abs(oxygen.LitTimeLimitSeconds - 120f) < 1f, "라이터를 켜 두면 2배로 줄어 약 2분",
            $"{ratio:F2}배 → 계속 켜 두면 {full / Mathf.Max(0.01f, ratio):F0}초");

        LighterController lighter = Object.FindFirstObjectByType<LighterController>(FindObjectsInactive.Include);
        Check(lighter != null, "라이터(LighterController)가 있음", lighter != null ? lighter.name : "없음");

        float f20 = oxygen.FractionForLitSeconds(20f);
        OxygenDeprivationEffect effect = Object.FindFirstObjectByType<OxygenDeprivationEffect>(FindObjectsInactive.Include);
        Check(effect != null, "산소 결핍 증상(OxygenDeprivationEffect)이 있음", "");
        if (effect != null)
        {
            bool bySeconds = ReadField<bool>(effect, "startBySeconds");
            float secs = ReadField<float>(effect, "startSecondsRemaining");
            Check(bySeconds && Mathf.Abs(secs - 20f) < 0.01f, "켜 둔 채 남은 20초부터 결핍 증상", $"남은 {secs:F0}초 = 산소 {f20 * 100f:F1}%(끄고 있으면 40초)");
        }

        AmbientSoundscape ambient = Object.FindFirstObjectByType<AmbientSoundscape>();
        if (ambient != null)
            Check(Mathf.Abs(ambient.HeartbeatThreshold - f20) < 0.001f, "심장 소리도 남은 20초부터", $"{ambient.HeartbeatThreshold * 100f:F1}%");

        EndHandler end = Object.FindFirstObjectByType<EndHandler>(FindObjectsInactive.Include);
        Check(end != null && end.fadeCanvas != null, "암전(EndHandler)과 FadeCanvas가 있음", end != null ? $"암전 {end.FadeDuration:F1}초" : "없음");

        GameFlowManager flow = Object.FindFirstObjectByType<GameFlowManager>();
        Check(flow != null, "게임 흐름(GameFlowManager)이 있음", flow != null ? flow.State.ToString() : "없음");
        if (flow != null)
        {
            string ko = ReadField<string>(flow, "failTitleKorean");
            float back = ReadField<float>(flow, "failReturnDelay");
            bool menu = ReadField<bool>(flow, "useTitleMenu");
            Check(ko == "탈출 실패", "실패 문구가 '탈출 실패'", ko);
            Check(menu && back > 0f, "실패 문구 뒤 저절로 타이틀로 돌아감", $"{back:F0}초 뒤");
        }

        Finish(null);
    }

    private static void CheckClip(AudioClip clip, string label)
    {
        Check(clip != null && clip.length > 0.02f && clip.samples > 0, $"{label} 만들어짐",
            clip != null ? $"{clip.length:F2}초" : "없음");
    }

    private static Vector3 CurrentTilt(TinCanSway sway)
    {
        sway.GetState(out Vector3 tilt, out _);
        return tilt;
    }

    private static Vector3 SafeAxis(TinCanSway sway)
    {
        Vector3 tilt = CurrentTilt(sway);
        return tilt.sqrMagnitude > 1e-12f ? tilt.normalized : Vector3.up;
    }

    /// <summary>
    /// dir 방향 바깥에서 통 쪽으로 손목을 옮길 때:
    /// 멀리서는 막지 않고, 3cm 들어가면 dir 쪽으로 꺼내 표면에서 멈추고, 12cm 들어가도 반대편으로 튀지 않고,
    /// 통을 완전히 지나면 막지 않는지(손이 붙잡혀 있지 않음) 봅니다. 25cm 결과는 참고로만 남깁니다.
    /// </summary>
    private static float TestApproach(Transform wrist, bool right, string label, Vector3 center, Vector3 dir)
    {
        Vector3 now = wrist.position;
        Vector3 far = center + dir * SearchStart;
        Vector3 pushFar = HandBlockers.ComputeHandPushCore(wrist, right, now, far + dir * 0.05f, far, out bool farPass);
        Check(pushFar == Vector3.zero && !farPass, $"{label}: 멀리서는 막지 않음", Cm(pushFar.magnitude));

        float contact = FindContact(wrist, right, now, center, dir);
        if (contact <= 0f)
        {
            Check(false, $"{label}: 닿는 거리 찾기", "끝까지 닿지 않음");
            return contact;
        }

        // 3cm 들어감 → dir 쪽으로 약 3cm 꺼내고, 꺼낸 뒤에는 더 밀 필요가 없어야 함
        Vector3 shallow = center + dir * (contact - 0.03f);
        Vector3 prev = center + dir * (contact + 0.05f);
        Vector3 push = HandBlockers.ComputeHandPushCore(wrist, right, now, prev, shallow, out bool pass1);
        float along = Vector3.Dot(push, dir);
        Vector3 after = HandBlockers.ComputeHandPushCore(wrist, right, now, prev, shallow + push, out _);
        Check(!pass1 && along > 0.015f && along < 0.06f && after.magnitude < 0.002f,
            $"{label}: 3cm 들어가면 표면에서 멈춤", $"닿는 거리 {Cm(contact)}, 꺼냄 {Cm(along)}, 남은 겹침 {Cm(after.magnitude)}");

        // 12cm 들어감 → 들어온 쪽(dir)으로 꺼냄(반대편으로 튀지 않음)
        Vector3 deep = center + dir * (contact - 0.12f);
        Vector3 pushDeep = HandBlockers.ComputeHandPushCore(wrist, right, now, prev, deep, out bool pass2);
        Check(!pass2 && Vector3.Dot(pushDeep, dir) > 0.08f,
            $"{label}: 12cm 들어가도 들어온 쪽으로 꺼냄", pass2 ? "통과됨(막아야 함)" : $"꺼냄 방향 성분 {Cm(Vector3.Dot(pushDeep, dir))}");

        // 25cm 들어감 → 참고(보정이 20cm를 넘으면 통과, 아니면 들어온 쪽으로 꺼냄)
        Vector3 quarter = center + dir * (contact - 0.25f);
        Vector3 pushQuarter = HandBlockers.ComputeHandPushCore(wrist, right, now, prev, quarter, out bool pass3);
        Report.AppendLine($"{Tag} 참고 — {label}: 25cm 넣었을 때 {(pass3 ? "통과(막지 않음)" : $"들어온 쪽으로 {Cm(Vector3.Dot(pushQuarter, dir))} 꺼냄")}");

        // 통을 완전히 지남 → 막지 않음(반대편에 손이 나타남)
        Vector3 through = center + dir * (contact - 0.80f);
        Vector3 pushThrough = HandBlockers.ComputeHandPushCore(wrist, right, now, prev, through, out bool pass4);
        Check(pass4 || pushThrough == Vector3.zero, $"{label}: 통을 완전히 지나면 막지 않음", pass4 ? "통과" : Cm(pushThrough.magnitude));
        return contact;
    }

    private static void TestHeldBox(Transform wrist, bool right, string handName, Vector3 center, Vector3 dir, string label, Vector3 size)
    {
        float emptyContact = FindContact(wrist, right, wrist.position, center, dir);

        // 손목에서 통 쪽(-dir)으로 뻗은 막대를 쥐었다고 가정합니다.
        var temp = new GameObject("DevSelfTest_HeldBox");
        try
        {
            // 손가락보다 멀리 뻗도록 손목에서 12cm 떨어진 곳부터 막대가 시작합니다.
            temp.transform.SetPositionAndRotation(wrist.position - dir * (size.z * 0.5f + 0.12f), Quaternion.LookRotation(-dir));
            var box = temp.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            HandBlockers.SetHeld(wrist, new Collider[] { box });

            float heldContact = FindContact(wrist, right, wrist.position, center, dir);
            Check(heldContact > emptyContact + 0.03f, $"{handName} {label} 든 채: 물체 끝에서 먼저 멈춤",
                $"빈손 닿는 거리 {Cm(emptyContact)} → 든 채 {Cm(heldContact)}");

            if (heldContact > 0f)
            {
                Vector3 now = wrist.position;
                Vector3 prev = center + dir * (heldContact + 0.05f);
                Vector3 target = center + dir * (heldContact - 0.03f);
                Vector3 push = HandBlockers.ComputeHandPushCore(wrist, right, now, prev, target, out bool pass);
                Vector3 after = HandBlockers.ComputeHandPushCore(wrist, right, now, prev, target + push, out _);
                Check(!pass && Vector3.Dot(push, dir) > 0.015f && after.magnitude < 0.002f,
                    $"{handName} {label} 든 채: 3cm 밀어도 통을 뚫지 않음", $"꺼냄 {Cm(Vector3.Dot(push, dir))}");
            }
        }
        finally
        {
            HandBlockers.ClearHeld(wrist);
            Object.DestroyImmediate(temp);
        }
    }

    /// <summary>자물쇠 쪽에서 손이 표면에 멈춰도 자물쇠 안내 거리(approachDistance) 안에 들어오는지 봅니다.</summary>
    private static void TestLockReach(Transform wrist, bool right, string handName, Vector3 center)
    {
        CombinationLockPuzzle puzzle = Object.FindFirstObjectByType<CombinationLockPuzzle>();
        Collider padlock = puzzle != null ? ReadField<Collider>(puzzle, "padlockCollider") : null;
        if (padlock == null || !padlock.enabled)
        {
            Report.AppendLine($"{Tag} 건너뜀 — {handName} 자물쇠 거리: 자물쇠가 없거나 이미 풀림");
            return;
        }

        float approach = ReadField<float>(puzzle, "approachDistance");
        Vector3 dir = padlock.bounds.center - center;
        if (dir.sqrMagnitude < 1e-6f)
            return;
        dir.Normalize();

        float contact = FindContact(wrist, right, wrist.position, center, dir);
        Vector3 now = wrist.position;
        Vector3 target = center + dir * (contact - 0.05f);
        Vector3 push = HandBlockers.ComputeHandPushCore(wrist, right, now, center + dir * (contact + 0.05f), target, out _);
        float distance = HandBlockers.MinDistanceTo(padlock, wrist, right, now, target + push);
        Check(distance <= approach, $"{handName} 자물쇠 쪽에서 멈춰도 안내가 뜨는 거리",
            $"자물쇠까지 {Cm(distance)} (기준 {Cm(approach)} 이내)");
    }

    /// <summary>center + dir * d 에 손목을 둘 때 처음 막히기 시작하는 d를 바깥에서부터 찾습니다.</summary>
    private static float FindContact(Transform wrist, bool right, Vector3 now, Vector3 center, Vector3 dir)
    {
        for (float d = SearchStart; d > 0f; d -= Step)
        {
            Vector3 target = center + dir * d;
            Vector3 push = HandBlockers.ComputeHandPushCore(wrist, right, now, center + dir * (d + 0.05f), target, out bool pass);
            if (push != Vector3.zero || pass)
                return d + Step;
        }

        return 0f;
    }

    private static T ReadField<T>(object target, string name)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        return field != null && field.GetValue(target) is T value ? value : default;
    }

    private static void Check(bool ok, string label, string detail)
    {
        total++;
        if (ok)
            passed++;
        Report.AppendLine($"{Tag} {(ok ? "통과" : "실패")} — {label} ({detail})");
    }

    private static string Cm(float meters) => $"{meters * 100f:F1}cm";
    private static string Mm(float meters) => $"{meters * 1000f:F1}mm";

    private static void Finish(string note)
    {
        if (!string.IsNullOrEmpty(note))
            Report.AppendLine($"{Tag} 참고 — {note}");
        Report.AppendLine($"{Tag} 결과: {total}개 중 {passed}개 통과");
        string text = Report.ToString();
        if (passed == total && total > 0)
            Debug.Log(text);
        else
            Debug.LogWarning(text);
    }
}
#endif
