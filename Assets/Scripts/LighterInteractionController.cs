using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PC 테스트용 마우스 입력으로 라이터를 가까운 손에 붙이고 손 표시를 전환합니다.
/// 손 리그와 씬 참조는 Inspector에서 연결해야 합니다.
/// </summary>
[DefaultExecutionOrder(34000)]
public sealed class LighterInteractionController : MonoBehaviour
{
    [Serializable]
    private sealed class HandBinding
    {
        [SerializeField] private Transform motionAnchor;
        [SerializeField] private Renderer[] handRenderers = Array.Empty<Renderer>();
        [SerializeField] private LighterGripPoseController gripPose;
        [SerializeField] private Vector3 lighterLocalPosition;
        [SerializeField] private Vector3 lighterLocalEulerAngles;

        internal Transform MotionAnchor => motionAnchor;
        internal Renderer[] HandRenderers => handRenderers;
        internal LighterGripPoseController GripPose => gripPose;
        internal Vector3 LighterLocalPosition => lighterLocalPosition;
        internal Quaternion LighterLocalRotation => Quaternion.Euler(lighterLocalEulerAngles);
    }

    [Header("손 연결")]
    [SerializeField] private HandBinding leftHand = new HandBinding();
    [SerializeField] private HandBinding rightHand = new HandBinding();
    [SerializeField, Min(0.01f)] private float grabDistance = 0.18f;
    [SerializeField] private Key releaseKey = Key.F;

    [Header("VR 잡기 입력")]
    [SerializeField] private InputActionReference leftGrabAction;
    [SerializeField] private InputActionReference rightGrabAction;

    [Header("라이터 물리")]
    [SerializeField] private Rigidbody lighterBody;
    [SerializeField] private Collider[] lighterColliders = Array.Empty<Collider>();
    [SerializeField] private BoxCollider coffinInterior;

    private HandBinding holdingHand;
    private Transform originalParent;
    private bool originalIsKinematic;
    private bool originalUseGravity;
    private bool originalDetectCollisions;
    private CollisionDetectionMode originalCollisionMode;
    private bool[] heldRenderStates;

    private void OnEnable()
    {
        Subscribe(leftGrabAction, OnLeftGrabPerformed, OnLeftGrabCanceled);
        Subscribe(rightGrabAction, OnRightGrabPerformed, OnRightGrabCanceled);
    }

    private void Awake()
    {
        if (lighterBody == null)
            lighterBody = GetComponent<Rigidbody>();

        if (lighterColliders == null || lighterColliders.Length == 0)
            lighterColliders = GetComponentsInChildren<Collider>(true);

        if (lighterBody == null)
            Debug.LogWarning("라이터 상호작용에 Rigidbody가 필요합니다.", this);
    }

    private void Update()
    {
        if (!Application.isFocused)
            return;

        if (Keyboard.current != null && Keyboard.current[releaseKey].wasPressedThisFrame)
        {
            ReleaseLighter();
            return;
        }

        if (Mouse.current == null || Cursor.lockState != CursorLockMode.Locked)
            return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
            HandleHandClick(leftHand);

        if (Mouse.current.rightButton.wasPressedThisFrame)
            HandleHandClick(rightHand);
    }

    private void FixedUpdate()
    {
        if (holdingHand == null && lighterBody != null && coffinInterior != null)
            KeepLighterInsideCoffin();
    }

    private void LateUpdate()
    {
        if (holdingHand != null && lighterBody != null && coffinInterior != null)
            KeepLighterInsideCoffin();
    }

    private void HandleHandClick(HandBinding hand)
    {
        if (holdingHand == hand)
        {
            ReleaseLighter();
            return;
        }

        if (holdingHand != null || hand == null || hand.MotionAnchor == null)
            return;

        if (Vector3.Distance(transform.position, hand.MotionAnchor.position) > grabDistance)
            return;

        GrabWithHand(hand);
    }

    private void TryGrabWithHand(HandBinding hand)
    {
        if (holdingHand == hand || holdingHand != null || hand == null || hand.MotionAnchor == null)
            return;

        if (Vector3.Distance(transform.position, hand.MotionAnchor.position) <= grabDistance)
            GrabWithHand(hand);
    }

    private void Subscribe(InputActionReference actionReference,
        Action<InputAction.CallbackContext> performed,
        Action<InputAction.CallbackContext> canceled)
    {
        if (actionReference == null || actionReference.action == null)
            return;

        actionReference.action.performed += performed;
        actionReference.action.canceled += canceled;
    }

    private void Unsubscribe(InputActionReference actionReference,
        Action<InputAction.CallbackContext> performed,
        Action<InputAction.CallbackContext> canceled)
    {
        if (actionReference == null || actionReference.action == null)
            return;

        actionReference.action.performed -= performed;
        actionReference.action.canceled -= canceled;
    }

    private void OnLeftGrabPerformed(InputAction.CallbackContext context)
    {
        if (context.ReadValue<float>() > 0.5f)
            TryGrabWithHand(leftHand);
    }

    private void OnRightGrabPerformed(InputAction.CallbackContext context)
    {
        if (context.ReadValue<float>() > 0.5f)
            TryGrabWithHand(rightHand);
    }

    private void OnLeftGrabCanceled(InputAction.CallbackContext context)
    {
        if (holdingHand == leftHand)
            ReleaseLighter();
    }

    private void OnRightGrabCanceled(InputAction.CallbackContext context)
    {
        if (holdingHand == rightHand)
            ReleaseLighter();
    }

    private void GrabWithHand(HandBinding hand)
    {
        if (lighterBody == null)
            return;

        holdingHand = hand;
        originalParent = transform.parent;
        originalIsKinematic = lighterBody.isKinematic;
        originalUseGravity = lighterBody.useGravity;
        originalDetectCollisions = lighterBody.detectCollisions;
        originalCollisionMode = lighterBody.collisionDetectionMode;

        lighterBody.linearVelocity = Vector3.zero;
        lighterBody.angularVelocity = Vector3.zero;
        lighterBody.isKinematic = true;
        lighterBody.useGravity = false;
        lighterBody.detectCollisions = false;

        // 손 리그 상위의 배율(예: 100배)을 라이터에 물려받지 않도록 월드 크기를 유지합니다.
        transform.SetParent(hand.MotionAnchor, true);
        transform.localPosition = hand.LighterLocalPosition;
        transform.localRotation = hand.LighterLocalRotation;

        SetHandVisible(hand, false);
        if (hand.GripPose != null)
            hand.GripPose.SetGripping(true);
    }

    private void ReleaseLighter()
    {
        if (holdingHand == null)
            return;

        HandBinding releasedHand = holdingHand;
        transform.SetParent(originalParent, true);

        if (lighterBody != null)
        {
            lighterBody.isKinematic = originalIsKinematic;
            lighterBody.useGravity = originalUseGravity;
            lighterBody.detectCollisions = originalDetectCollisions;
            lighterBody.collisionDetectionMode = originalCollisionMode;
            lighterBody.linearVelocity = Vector3.zero;
            lighterBody.angularVelocity = Vector3.zero;
        }

        if (releasedHand.GripPose != null)
            releasedHand.GripPose.SetGripping(false);
        RestoreHandVisibility(releasedHand);
        holdingHand = null;
        heldRenderStates = null;
    }

    private void SetHandVisible(HandBinding hand, bool visible)
    {
        Renderer[] renderers = hand.HandRenderers;
        if (renderers == null)
            return;

        if (!visible)
        {
            heldRenderStates = new bool[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null)
                    continue;

                heldRenderStates[i] = renderer.enabled;
                renderer.enabled = false;
            }

            return;
        }

        RestoreHandVisibility(hand);
    }

    private void RestoreHandVisibility(HandBinding hand)
    {
        Renderer[] renderers = hand.HandRenderers;
        if (renderers == null || heldRenderStates == null)
            return;

        int count = Mathf.Min(renderers.Length, heldRenderStates.Length);
        for (int i = 0; i < count; i++)
        {
            if (renderers[i] != null)
                renderers[i].enabled = heldRenderStates[i];
        }
    }

    private void KeepLighterInsideCoffin()
    {
        Bounds worldBounds = GetLighterWorldBounds();
        Transform areaTransform = coffinInterior.transform;
        Vector3 halfSize = coffinInterior.size * 0.5f;
        Vector3 centerLocal = areaTransform.InverseTransformPoint(worldBounds.center) - coffinInterior.center;
        Vector3 extentsLocal = WorldExtentsInAreaSpace(worldBounds.extents, areaTransform);
        Vector3 allowed = Vector3.Max(Vector3.zero, halfSize - extentsLocal);
        Vector3 clampedCenter = new Vector3(
            Mathf.Clamp(centerLocal.x, -allowed.x, allowed.x),
            Mathf.Clamp(centerLocal.y, -allowed.y, allowed.y),
            Mathf.Clamp(centerLocal.z, -allowed.z, allowed.z));
        Vector3 correctionLocal = clampedCenter - centerLocal;

        if (correctionLocal.sqrMagnitude <= 0f)
            return;

        Vector3 correctionWorld = areaTransform.TransformVector(correctionLocal);
        if (holdingHand != null)
        {
            transform.position += correctionWorld;
            return;
        }

        lighterBody.position += correctionWorld;
        Vector3 localVelocity = areaTransform.InverseTransformVector(lighterBody.linearVelocity);
        if (!Mathf.Approximately(correctionLocal.x, 0f)) localVelocity.x = 0f;
        if (!Mathf.Approximately(correctionLocal.y, 0f)) localVelocity.y = 0f;
        if (!Mathf.Approximately(correctionLocal.z, 0f)) localVelocity.z = 0f;
        lighterBody.linearVelocity = areaTransform.TransformVector(localVelocity);
    }

    private Bounds GetLighterWorldBounds()
    {
        bool hasBounds = false;
        Bounds result = new Bounds(transform.position, Vector3.zero);
        if (lighterColliders == null)
            return result;

        foreach (Collider lighterCollider in lighterColliders)
        {
            if (lighterCollider == null || !lighterCollider.enabled)
                continue;

            if (!hasBounds)
            {
                result = lighterCollider.bounds;
                hasBounds = true;
            }
            else
            {
                result.Encapsulate(lighterCollider.bounds);
            }
        }

        return result;
    }

    private static Vector3 WorldExtentsInAreaSpace(Vector3 worldExtents, Transform areaTransform)
    {
        Vector3 axisX = areaTransform.InverseTransformVector(Vector3.right);
        Vector3 axisY = areaTransform.InverseTransformVector(Vector3.up);
        Vector3 axisZ = areaTransform.InverseTransformVector(Vector3.forward);
        return new Vector3(
            Mathf.Abs(axisX.x) * worldExtents.x + Mathf.Abs(axisX.y) * worldExtents.y + Mathf.Abs(axisX.z) * worldExtents.z,
            Mathf.Abs(axisY.x) * worldExtents.x + Mathf.Abs(axisY.y) * worldExtents.y + Mathf.Abs(axisY.z) * worldExtents.z,
            Mathf.Abs(axisZ.x) * worldExtents.x + Mathf.Abs(axisZ.y) * worldExtents.y + Mathf.Abs(axisZ.z) * worldExtents.z);
    }

    private void OnDisable()
    {
        Unsubscribe(leftGrabAction, OnLeftGrabPerformed, OnLeftGrabCanceled);
        Unsubscribe(rightGrabAction, OnRightGrabPerformed, OnRightGrabCanceled);
        ReleaseLighter();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
            ReleaseLighter();
    }
}
