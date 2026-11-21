# BURIED 작업 인수인계

작성일: 2026-11-21  
목적: 다른 PC에서 현재 작업을 안전하게 이어가기 위한 기준선과 절차

## 현재 기준선

- 프로젝트: `D:\BURIED`
- Unity: `6000.3.10f1`
- 빌드 씬: `Assets/Scenes/SampleScene.unity`
- Unity 에디터에서 최근 저장한 테스트 씬: `Assets/Scenes/SampleScene_WorldFramePrototype.unity`
- 현재 브랜치: `feature/step2-hand-apply`
- 원격 기준: 정리 커밋을 마친 뒤 `origin/feature/step2-hand-apply`보다 로컬 커밋 5개 앞서 있음. 아직 푸시하지 않았다.
- Play 모드: 정지 상태
- VR 검증: 미완료

이 인수인계 상태는 선택 검토한 파일만 세 개의 로컬 커밋으로 기록한 기준이다. `Assets/_Recovery/`의 복구 파일, 사용하지 않는 `GleechiRig_Renderer0_* 1.asset` 중복 메시, Unity 생성 `BURIED.slnx`는 커밋하지 않고 작업 폴더에 보존한다. 이 상태에서 `reset`, `restore`, `clean`, 일괄 삭제를 실행하지 않는다.

## 이번 세션에서 완료한 범위

1. Standalone XR 자동 초기화를 켜고 OpenXR/Meta Quest Touch Plus 구성을 기록했습니다.
2. `SampleScene`에 XRRig와 Camera Offset을 구성하고, SDK 원본이 아닌 프로젝트 소유 손 프리팹 Variant를 연결했습니다.
3. `ControllerHandPoseBridge`를 추가해 실제 XR 장치가 활성화된 세션에서만 런타임 좌우 컨트롤러 포즈를 `Clavicle_L`/`Clavicle_R`에 전달하도록 했습니다. PC 에디터에서는 PC 시뮬레이터 경로가 손 포즈를 담당합니다.
4. `OxygenManager`의 매 프레임 로그를 기본 비활성화하고 개발용 로그 주기를 Inspector에 노출했습니다. 산소 값과 기존 이벤트 연결은 유지했습니다.
5. 프로젝트 구조, 정리 후보, 최적화 기준선, VR 확인 순서를 문서화했습니다.
6. `SampleScene_WorldFramePrototype`에 라이터 상호작용을 연결했습니다. 경계 계산용 `/Box` BoxCollider는 Trigger로 설정하고, 실제 관 MeshCollider는 유지했습니다. 라이터 Transform 크기는 1.5배, 손목 기준 잡기 거리는 0.25m이며, 씬에는 카메라 Tracked Pose Driver 설정도 저장했습니다.

## 확인 결과와 미해결 사항

### PC 확인

- Unity 6000.3.10f1에서 마지막 재컴파일 요청은 `No scripts needed recompilation`으로 끝났고 컴파일 실패 플래그는 없었습니다.
- PC 시뮬레이터에서 `D` 입력으로 왼손 컨트롤러, `UpArrow` 입력으로 오른손 컨트롤러와 `Wrist_R`가 움직였습니다.
- 산소 매 프레임 로그 폭증은 재현되지 않았습니다.
- 오른손 경로는 런타임 위치 변화가 확인됐지만, 왼손 메시의 최종 화면 포즈는 완전히 판정하지 않았습니다.
- 라이터 테스트에서 좌우 손목/Renderer 참조와 Rigidbody/Collider 연결은 확인했습니다. 경계 BoxCollider Trigger, 라이터 1.5배, 잡기 거리 0.25m도 저장했습니다.
- 라이터 낙하·정착·마우스 잡기·손 접촉은 해결 확인되지 않았습니다. Play 테스트 중 Player Loop가 첫 프레임 이후 진행되지 않았고 에디터가 정지 상태로 바뀌었습니다. 사용자는 문제가 남아 있다고 보고했으며 세부 재현 결과는 다음 세션에서 다시 받아야 합니다.

### VR 확인 필요

- 실제 Quest 3S에서 OpenXR이 컨트롤러 위치·회전을 제공하는지 확인하지 못했습니다.
- 이전 진단 세션에서는 실제 Quest 중 좌우 `ActionBasedController` Transform이 정지해 있었습니다. 따라서 다음 PC에서 먼저 XR 입력 자체가 들어오는지 확인한 뒤 브리지 문제와 구분해야 합니다.
- 왼손 중복·깜빡임, 양손 좌우 대응, 손가락/그립 상호작용은 아직 해결 판정하지 않습니다.
- 라이터의 VR GrabLeft/GrabRight InputActionReference는 비어 있습니다. PC 마우스 파지 경로도 실제 동작 확인 전입니다.

## 다른 PC로 옮기는 방법

### 권장: 작업 폴더 전체 복사

복구 파일과 미사용 중복 메시 등은 커밋에서 의도적으로 제외해 작업 폴더에 남겨 두었습니다. 다른 PC에서 Git으로 이어갈 때는 이들 로컬 파일이 전달되지 않는다는 점에 유의합니다.

1. 이 PC에서 Unity와 관련 실행을 종료합니다.
2. `D:\BURIED` 전체를 다른 PC로 복사합니다.
3. 복사할 때 `Library`, `Temp`, `Logs`, `UserSettings`는 제외해도 됩니다. 다음은 반드시 보존합니다.
   - `Assets/`
   - `Packages/`
   - `ProjectSettings/`
   - `Build_Prj/` (현재 저장소에 추적된 파일이므로 정책상 보존)
   - `.git/`와 문서 파일
4. 다른 PC에서 Unity Hub로 `6000.3.10f1`을 선택해 프로젝트를 엽니다.
5. 패키지 임포트와 컴파일이 끝날 때까지 기다립니다. 첫 임포트 중에는 씬을 저장하지 않습니다.
6. 아래 기준선 명령으로 파일 상태를 확인합니다.

```powershell
Set-Location D:\BURIED
git status --short --branch
git branch --show-current
Get-Content ProjectSettings/ProjectVersion.txt
```

### Git을 이용할 때의 주의

프로젝트 변경은 코드/설정, 손 메시·프리팹, 씬 변경으로 나눠 로컬 커밋했다. 원격에는 아직 푸시하지 않았으므로 다른 PC에서는 이 브랜치의 최신 커밋을 받을 수 없다. 다른 PC로 가져가기 전 이 브랜치를 푸시하거나, Git 메타데이터를 포함해 전체 작업 폴더를 복사한다. `git add -A`는 사용하지 않고 검토한 파일만 선택적으로 추가한다.

## 반드시 함께 확인할 파일

### 새로 추가되었거나 미추적 상태인 파일

- `Assets/Scripts/ControllerHandPoseBridge.cs`
- `Assets/Scripts/ControllerHandPoseBridge.cs.meta`
- `Assets/Scripts/LighterGripPoseController.cs` 및 `.meta`
- `Assets/Scripts/LighterInteractionController.cs` 및 `.meta`
- `Assets/Editor/` 손 메시 분리·Variant 작성 도구
- `Assets/ProjectOwned/Hands/` 프로젝트 소유 손 모델·분리 메시·검증 프리팹
- `Assets/Prefabs/ReplayBaseLinePhysicalHand_Lighter.prefab` 및 `.meta`
- `Assets/Scenes/SampleScene_WorldFramePrototype.unity` 및 `.meta`
- `Assets/XR/Loaders/OculusLoader.asset` 및 `.meta`
- `Assets/XR/Settings/OculusSettings.asset` 및 `.meta`
- `docs/CLEANUP_CANDIDATES.md`
- `docs/OPTIMIZATION_BASELINE.md`
- `docs/PROJECT_STRUCTURE.md`
- 이 문서 `docs/HANDOFF.md`

`Assets/_Recovery/0 (1).unity`, `Assets/_Recovery/0 (1).unity.meta`, `Assets/_Recovery/0 (2).unity`, `Assets/_Recovery/0 (2).unity.meta`, `BURIED.slnx`도 현재 사용자 작업 트리에 있으므로 삭제하거나 덮어쓰지 않습니다.

### 수정된 파일

- `Assets/Scenes/SampleScene.unity`
- `Assets/Scripts/OxygenManager.cs`
- `Assets/XR/XRGeneralSettingsPerBuildTarget.asset`
- `Packages/manifest.json`
- `Packages/packages-lock.json`
- `ProjectSettings/EditorBuildSettings.asset`
- `ProjectSettings/ProjectSettings.asset`
- `docs/DEVLOG.md`
- `docs/VR_CHECKLIST.md`

## 다른 PC에서 이어갈 첫 작업

1. `git status` 결과가 위 파일을 포함하는지 확인합니다. 예상 밖의 변경이 있으면 먼저 멈추고 원인을 기록합니다.
2. Unity Console의 컴파일 오류가 0인지 확인합니다.
3. Unity에서 `SampleScene_WorldFramePrototype`을 열어 경계 BoxCollider가 Trigger인지, 라이터 크기/잡기 거리와 Rigidbody·MeshCollider 설정이 저장된 값인지 확인합니다.
4. PC Play에서 실제 Game 뷰 Player Loop가 진행되는지 먼저 확인하고, 라이터의 낙하·정착·좌우 마우스 클릭 파지·손 표시 복원·관 경계 유지 순서로 테스트합니다. 현재 이 항목은 미해결입니다.
5. VR GrabLeft/GrabRight 입력 참조를 구성한 뒤 Quest 3S에서 좌우 컨트롤러 파지와 실제 손 포즈를 별도로 확인합니다.
6. 실제 Quest 입력이 들어오지 않으면 브리지나 메시를 추가 수정하기 전에 OpenXR 런타임·Link 연결·컨트롤러 프로필을 점검합니다.
7. VR 기준선이 확보된 뒤에만 `docs/CLEANUP_CANDIDATES.md`의 후보를 비활성화→확인→삭제 순서로 검토합니다. `Build_Prj`, `Assets/Samples`, VirtualGrasp SDK, `_Recovery`는 삭제하지 않습니다.

## 문서 위치

- 구조와 보존 영역: `docs/PROJECT_STRUCTURE.md`
- 정리 후보와 참조 결과: `docs/CLEANUP_CANDIDATES.md`
- 최적화 기준선: `docs/OPTIMIZATION_BASELINE.md`
- 대여 세션용 VR 절차: `docs/VR_CHECKLIST.md`
- 변경 이력: `docs/DEVLOG.md`

이 인수인계 문서는 씬·프리팹·프로젝트 설정을 변경하지 않으며, VR 검증 완료를 의미하지 않습니다.
