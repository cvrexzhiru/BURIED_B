# BURIED 프로젝트 구조

## 문서 목적

이 문서는 현재 정립된 기획과 활성 씬 기준으로 프로젝트의 역할을 구분한다. 정리 단계에서 파일을 이동하거나 삭제하기 전에 이 문서와 `CLEANUP_CANDIDATES.md`를 먼저 갱신한다.

## 활성 런타임 구성

활성 씬은 `Assets/Scenes/SampleScene.unity`다.

```text
SampleScene
├─ Managers
│  ├─ OxygenManager
│  └─ EndHandler
├─ Box
│  └─ 연료/산소 게이지 Slider
├─ InputManager
│  ├─ InputActionManager
│  ├─ PcSimulatorHandControls
│  └─ ControllerHandPoseBridge
├─ XR Device Simulator
├─ Lighter_FBX
└─ XRRig
   └─ Camera Offset
      └─ ReplayBaseLinePhysicalHand_BURIED
         ├─ Main Camera
         ├─ GleechiLib
         └─ GleechiRig
            ├─ GleechiHandMesh
            └─ GleechiHandRig
               ├─ Clavicle_L ... Wrist_L
               └─ Clavicle_R ... Wrist_R
```

현재 기획상 플레이어는 이동하지 않고, 헤드셋 시점과 손 상호작용만 사용한다. 따라서 XR Origin에 이동·텔레포트 기능을 추가하는 것은 정리 범위가 아니다.

## 코드 역할

| 파일 | 현재 확인된 역할 | 상태 |
|---|---|---|
| `Assets/Scripts/OxygenManager.cs` | 산소/연료 감소, 게이지 이벤트, 고갈 이벤트 | 활성 씬 사용 |
| `Assets/Scripts/EndHandler.cs` | 산소 고갈 시 암전 | 활성 씬 사용 |
| `Assets/Scripts/PcSimulatorHandControls.cs` | PC 전용 손 키 입력, 시점 회전, 관 경계 | 활성 씬 사용 |
| `Assets/Scripts/ControllerHandPoseBridge.cs` | XRI 런타임 컨트롤러 포즈를 손 루트에 전달하려는 개발 단계 브리지 | 활성 씬 사용, VR 검증 필요 |
| `Assets/Scripts/LighterController.cs` | 라이터 토글 및 산소 추가 소모 | SampleScene 직접 참조 미확인, `_Recovery` 참조 확인 |
| `Assets/Scripts/PhysicsHand.cs` | Rigidbody 기반 손 추적 후보 | 프로젝트 참조 미확인 |

`Oxygen` 명칭은 기획의 연료와 같은 개념이므로 승인 전까지 변경하지 않는다.

## XR·VirtualGrasp 구성

- `Assets/Prefabs/ReplayBaseLinePhysicalHand_BURIED.prefab`: SDK 원본의 프로젝트 소유 Variant
- `Assets/com.gleechi.unity.virtualgrasp`: VirtualGrasp SDK 원본. 수정·이동·삭제하지 않는다.
- `Assets/Resources/VG_XRI_Actions.inputactions`: 좌우 위치·회전·트리거·그립·햅틱 액션
- `Assets/XR/XRGeneralSettingsPerBuildTarget.asset`: Standalone OpenXR Loader와 자동 초기화 설정
- `Assets/XR/Settings/OpenXRPackageSettings.asset`: OpenXR 프로필 설정. Unity 자동 갱신 파일
- `Assets/XR/Loaders/OculusLoader.asset`, `Assets/XR/Settings/OculusSettings.asset`: 현재 사용자 변경으로 추가된 Oculus 설정
- `Assets/Samples/XR Interaction Toolkit/3.3.2/XR Device Simulator/XR Device Simulator.prefab`: `SampleScene`의 PC 개발용 시뮬레이터가 참조
- `Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets/XRI Default Input Actions.inputactions`: `SampleScene`의 XRI 입력 액션이 참조
- `Assets/com.gleechi.unity.virtualgrasp/Samples/Tests/Resources/Testing/ReplayBaseLinePhysicalHand.prefab`: 프로젝트 소유 핸드 Variant의 원본

현재 VR 손 문제는 정리 단계에서 수정하지 않는다. 컨트롤러 입력 경로와 VirtualGrasp 갱신 경로를 별도 진단한 뒤 수정한다.

## 보존 영역

- `Assets/_Recovery/`: 복구 씬. 삭제·이동·편집하지 않는다.
- VirtualGrasp SDK 원본
- 현재 사용자가 추가한 Oculus/OpenXR 설정
- `BURIED.slnx` 및 기존 사용자 변경

## 정리 원칙

1. 먼저 참조를 검색한다.
2. 삭제 후보는 비활성화와 PC 검증을 먼저 한다.
3. 사용자 확인 전에는 삭제하지 않는다.
4. 씬·프리팹 YAML을 직접 편집하지 않는다.
5. Unity 생성물과 알려진 자동 갱신 파일은 일반 정리 대상에서 제외한다.
