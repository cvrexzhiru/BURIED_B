using System;
using UnityEngine;
using VirtualGrasp;

/// <summary>
/// VirtualGrasp가 손 포즈를 갱신한 뒤 지정한 손가락 관절에 파지 회전을 더합니다.
/// </summary>
[DefaultExecutionOrder(33000)]
public sealed class LighterGripPoseController : MonoBehaviour
{
    [Serializable]
    private sealed class FingerJointPose
    {
        [SerializeField] private Transform joint;
        [SerializeField] private Vector3 closedLocalEulerOffset;

        [NonSerialized] internal bool hasLastAppliedRotation;
        [NonSerialized] internal Quaternion lastAppliedRotation;
        [NonSerialized] internal Quaternion lastAppliedOffset;

        internal Transform Joint => joint;
        internal Vector3 ClosedLocalEulerOffset => closedLocalEulerOffset;
    }

    [Header("파지 포즈")]
    [SerializeField] private FingerJointPose[] fingerJoints = Array.Empty<FingerJointPose>();
    [SerializeField, Min(0f)] private float blendSpeed = 8f;

    private float gripAmount;
    private float targetGripAmount;
    private int lastAppliedFrame = -1;

    private void OnEnable()
    {
        VG_Controller.OnPostUpdate.AddListener(ApplyGripPoseAfterVirtualGrasp);
    }

    private void OnDisable()
    {
        VG_Controller.OnPostUpdate.RemoveListener(ApplyGripPoseAfterVirtualGrasp);
        if (fingerJoints == null)
            return;

        foreach (FingerJointPose pose in fingerJoints)
        {
            if (pose == null || pose.Joint == null || !pose.hasLastAppliedRotation)
                continue;

            if (Quaternion.Angle(pose.Joint.localRotation, pose.lastAppliedRotation) < 0.05f)
                pose.Joint.localRotation *= Quaternion.Inverse(pose.lastAppliedOffset);

            pose.hasLastAppliedRotation = false;
        }
    }

    /// <summary>라이터를 잡거나 놓을 때 호출합니다.</summary>
    public void SetGripping(bool gripping)
    {
        targetGripAmount = gripping ? 1f : 0f;
    }

    private void ApplyGripPoseAfterVirtualGrasp()
    {
        if (lastAppliedFrame == Time.frameCount)
            return;

        lastAppliedFrame = Time.frameCount;
        float step = blendSpeed <= 0f ? 1f : blendSpeed * Time.deltaTime;
        gripAmount = Mathf.MoveTowards(gripAmount, targetGripAmount, step);

        if (fingerJoints == null)
            return;

        foreach (FingerJointPose pose in fingerJoints)
        {
            if (pose == null || pose.Joint == null)
                continue;

            Quaternion baseRotation = pose.Joint.localRotation;
            if (pose.hasLastAppliedRotation &&
                Quaternion.Angle(baseRotation, pose.lastAppliedRotation) < 0.05f)
            {
                baseRotation = baseRotation * Quaternion.Inverse(pose.lastAppliedOffset);
            }

            Quaternion gripOffset = Quaternion.Euler(pose.ClosedLocalEulerOffset * gripAmount);
            Quaternion appliedRotation = baseRotation * gripOffset;
            pose.Joint.localRotation = appliedRotation;
            pose.lastAppliedOffset = gripOffset;
            pose.lastAppliedRotation = appliedRotation;
            pose.hasLastAppliedRotation = true;
        }
    }
}
