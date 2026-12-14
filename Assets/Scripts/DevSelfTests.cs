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
