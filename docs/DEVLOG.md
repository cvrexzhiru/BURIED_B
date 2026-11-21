# 개발 로그

## 2026-11-21 — 라이터 시제품 씬 연결과 인수인계 기준선

- 상태: [컴파일 확인 완료] / [PC 런타임 미해결] / [VR 검증 필요]
- 한 일: `SampleScene_WorldFramePrototype`에 손별 메시 Variant, 라이터 Rigidbody/Collider와 `LighterInteractionController`를 연결하고 카메라 Tracked Pose Driver를 추가했다. 사용자가 PC 테스트에서 낙하·잡기·떨림·크기·손 접촉 문제가 남았다고 보고한 뒤 `/Box` 경계 BoxCollider를 Trigger로 바꾸고, `Lighter_FBX` 크기를 1.5배, `grabDistance`를 0.25m로 조정했다. 관 MeshCollider는 유지했다.
- 확인 결과: Unity 6000.3.10f1 재컴파일 요청은 `No scripts needed recompilation`으로 끝났고 컴파일 실패는 없었다. 씬의 좌우 손목과 Renderer 참조는 유효하다. 변경 내용은 사용자 승인 후 `Assets/Scenes/SampleScene_WorldFramePrototype.unity`에 저장했다. Play 테스트에서 Game View 캡처는 얻었지만 Editor 상태가 정지로 바뀌었고 Player Loop가 첫 프레임 이후 진행되지 않아 물리 낙하·잡기 동작을 판정하지 못했다. 사용자는 문제가 남아 있다고 보고했다.
- 확인하지 못한 것: 라이터가 관 바닥에 안착하는지, 좌우 마우스 클릭으로 가까운 손에 붙는지, 잡은 손만 숨는지, 손과 물체 접촉 및 크기가 적절한지 확인하지 못했다. VR GrabLeft/GrabRight InputActionReference도 연결되지 않았다.
- 다음 할 일: 다음 PC 세션에서 Play 루프가 진행되는지 먼저 확인하고 낙하·정착, 왼손/오른손 접근 파지, 손 표시, 해제, 경계 동작을 재검증한다. 이후 별도 VR 입력 연결·Quest 검증을 진행한다.
- 변경 파일: 테스트 씬, `LighterInteractionController.cs`, 손 메시 Variant 및 에셋, XR 설정, `docs/HANDOFF.md`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-21 — 라이터 작업 준비: 손 메시 좌우 분리 가능성 조사

- 상태: [PC 검증 완료: 도구 컴파일·좌우 메시·검증 프리팹 생성] / [PC 시각 검증 필요] / [VR 검증 필요]
- 확인 결과: 활성 손 모델에는 좌우가 하나의 `SkinnedMeshRenderer`와 메시로 들어 있다. VirtualGrasp의 손별 센서 비활성화는 메시 숨김이 아니며 아바타 메시 토글은 전체 손을 대상으로 한다. SDK 원본 FBX를 복사한 프로젝트 소유 모델에서 손 본 가중치 기준으로 분리 도구를 실행했고 왼손 5,026개, 오른손 5,026개 삼각형을 확인했다. 공통 삼각형은 0개였다.
- 한 일: 원본을 수정하지 않고 `Assets/ProjectOwned/Hands/GleechiRig_SplitSource.fbx` 복사본을 만들고 복사본만 Read/Write를 켰다. `Assets/Editor/GleechiHandMeshSplitter.cs`를 추가해 좌우 메시를 생성하고 좌우 숨김 테스트 프리팹을 만든다. 생성 프리팹은 원본 렌더러를 끄고 별도 자식 렌더러를 사용한다. 첫 실행에서 같은 오브젝트에 렌더러를 중복 추가하려다 실패해 임시 오브젝트를 정리하고 도구를 수정했다. 수정 후 재컴파일과 프리팹 생성이 성공했다.
- 생성물: `Assets/ProjectOwned/Hands/Generated/GleechiRig_Split_All.prefab`, `GleechiRig_Split_LeftHidden.prefab`, `GleechiRig_Split_RightHidden.prefab`, 좌우 메시 에셋. 첫 실패 실행에서 만들어진 `GleechiRig_Renderer0_LeftHand 1.asset`과 `GleechiRig_Renderer0_RightHand 1.asset`은 사용되지 않는 중복 에셋으로 남아 있으며 삭제하지 않았다.
- 확인하지 못한 것: Prefab의 숨김 토글 상태는 에셋에서 확인했지만 Game 뷰에서 손목 경계와 피부 메시가 자연스럽게 보이는지 확인하지 않았다. 실제 라이터를 쥐는 손가락 포즈, PC 획득 입력, Quest 3S 표시도 미확인이다.
- 다음 할 일: 검증 프리팹을 시각적으로 확인해 손목 경계와 좌우 숨김이 자연스러운지 판단한다. 이후 손 파지 포즈와 라이터 획득을 별도 단계로 구현하고 `LighterController`의 점화·산소 설정을 Inspector에서 변경하기 쉽게 정리한다.
- 변경 파일: `Assets/Editor/GleechiHandMeshSplitter.cs`와 `.meta`, `Assets/ProjectOwned/Hands/`의 복사 모델·분리 메시·검증 프리팹 및 `.meta`, 이 문서와 `docs/VR_CHECKLIST.md`. 활성 씬은 저장하지 않았다.

## 2026-11-21 — 단계 2 보완: 고정 팔꿈치와 손가락 경계의 불가능한 구간 제거

- 상태: [원인 확인·재컴파일 완료·상하 키 PC 확인] / [PC 경계·안정성 추가 확인 필요] / [VR 검증 필요]
- 근본 원인: 임시 제한점 로그에서 양손 모두 팔꿈치 보수 분기가 켜졌고, 팔꿈치는 아래쪽 경계에서 +0.00291 이동 보정을 요구하는 반면 엄지 끝점은 위쪽에서 -0.00450을 요구했다. 허용 보정 구간이 역전되어 `ClampToShiftRange`가 중간값을 반환했고, 키 입력을 거의 상쇄했다. 실제 로그 예: `허용보정Y=[0.00291,-0.00450]`, 아래 제한점 `팔꿈치 고정점`, 위 제한점 `손가락 ThumbC_R_end 끝점`.
- 한 일: `PcSimulatorHandControls.cs`에서 이동하지 않는 팔꿈치를 손목 이동 보정 구간에 넣는 보수 분기를 제거했다. 팔뚝 여유는 움직이는 손목 끝점에 계속 적용하고, 손목·손바닥·손가락 캡슐 경계와 키 매핑은 유지한다. 원인 확인용 임시 진단 로그를 제거했다.
- 확인 결과: Unity 6000.3.10f1 재컴파일 성공, 컴파일 실패 플래그 해제, 재컴파일 직후 Console 오류 0건이다. 사용자가 Play에서 Q/E와 쉼표/마침표 키 테스트 후 상하 이동이 정상 작동한다고 확인했다. Play는 정지 상태이며 활성 시제품 씬은 dirty가 아니다. Play 시작/정지 전후 Git 상태는 동일하다.
- 별도 로그: 테스트 종료 중 XR Device Simulator UI의 오른손 활성화(`Main/Manipulate Right`/Space) 경로에서 NullReference 2건이 기록됐고, VirtualGrasp가 `vg-grasps-userstudy.db`를 저장하지 못했다는 경고 1건이 기록됐다. 손 상하 키 제한 수정의 컴파일 오류는 아니며 이번 변경 범위 밖으로 남긴다.
- 확인하지 못한 것: 모든 관 경계에서 손가락/손바닥이 빠져나가지 않는지, 키를 놓은 뒤 떨림이 없는지, 양손 접촉을 별도로 검증하지 않았다. Quest 3S 테스트도 하지 않았다.
- 다음 할 일: 짧은 PC 세션에서 경계와 키를 놓은 뒤 안정성을 확인한다. Quest 3S에서는 실제 입력 추적, 손 위치 제한과 접촉을 별도로 확인하고 VR 검증 필요 상태를 유지한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서, `docs/VR_CHECKLIST.md`.

## 2026-11-21 — 단계 2 보완: 상하 이동 미해결 원인별 경계 진단

- 상태: [진단 코드 재컴파일 완료·오류 0건] / [PC 로그 수집 필요] / [VR 검증 필요]
- 확인 결과: 고정 팔꿈치를 정상 범위일 때 손목 이동 구간에서 분리한 직전 수정 후에도 사용자가 키 테스트에서 변화를 확인하지 못했다. 직전 가설만으로는 충분하지 않았다. 씬 조회에서 입력 컴포넌트의 손목 참조가 각각 `Elbow_L/Wrist_L`, `Elbow_R/Wrist_R` 계층을 가리키며, 관 Box 높이는 0.5m다. 현재 증상은 손목·손바닥·손가락 캡슐 중 다른 제한점이 이동을 막거나 팔꿈치 보수 분기가 켜지는지 실행 중 확인해야 한다.
- 한 일: 이동 처리는 바꾸지 않고, 상하 키를 누를 때 0.5초 간격으로 기준 손목 Y, 요청 손목 Y, 보정 허용 구간, 실제 보정, 최종 Y, 아래/위 제한점 이름과 팔꿈치 보수 분기 상태를 출력하도록 `PcSimulatorHandControls.cs`에 임시 계측을 추가했다. 진단은 `LateUpdate.AfterMovement`에서만 출력한다.
- 확인 결과: 첫 재컴파일에서 C# 9의 보간 문자열 줄바꿈 오류 1건을 발견했다. 로그 값을 지역 변수로 분리해 수정한 뒤 다시 재컴파일했다. 최종 `recompile_status`는 완료·컴파일 실패 아님이며 Unity Console 현재 오류는 0건이다. 기존 `ActionBasedController` 사용 중단 경고 4건은 남아 있다. Play는 시작하지 않았다.
- 확인하지 못한 것: 임시 진단 코드 재컴파일과 Play 로그 수집을 아직 하지 않았다. Quest 3S 확인도 하지 않았다.
- 다음 할 일: Play를 별도 승인받아 실행한다. Game 뷰에서 Q/E와 쉼표/마침표를 눌러 로그에 나타난 실제 제한점을 특정하고, 확인된 원인에 맞는 별도 최소 수정 계획을 제안한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서, `docs/VR_CHECKLIST.md`.

## 2026-11-21 — 단계 2 보완: 고정 팔꿈치가 손목 상하 이동을 제한하던 경계 계산 수정

- 상태: [컴파일 완료·PC 테스트에서 수정 효과 없음] / [후속 진단 진행 중] / [VR 검증 필요]
- 근본 원인: 진단 로그에서 Q/E와 쉼표/마침표의 키 상태 및 손별 로컬 Y 입력 누적은 정상으로 확인됐다. `ClampHandPoseToCoffin`이 손목 이동 가능 구간을 계산할 때 손목과 함께 움직이지 않는 팔꿈치까지 같은 이동량으로 취급해 팔꿈치의 위치가 손목의 상하 이동을 약 1~2mm 범위로 잘라내고 있었다.
- 한 일: `Assets/Scripts/PcSimulatorHandControls.cs`에서 팔꿈치가 관 경계 여유 범위 안에 있으면 고정점으로만 검사하고 손목 이동량 계산에서 제외했다. 팔꿈치가 이미 여유 범위를 벗어난 경우에는 기존의 보수적 제한을 유지한다. 손목·손바닥·손가락 경계 계산과 입력 매핑, 씬은 변경하지 않았다. 원인 확인에 사용한 임시 진단 로그와 렌더 직전 진단 연결을 제거했다.
- 확인 결과: 진단 단계에서 키 입력이 실제로 감지되고 해당 손의 Y 오프셋이 매 프레임 변하는 것을 확인했다. 수정 후 Unity 6000.3.10f1 재컴파일은 성공했고 컴파일 오류는 0건이다. 사용자의 후속 Play 테스트에서는 화면상 변화가 없다고 보고돼 수정 효과가 확인되지 않았다. 기존 `ControllerHandPoseBridge.cs`의 `ActionBasedController` 사용 중단 경고 4건은 남아 있다. 씬은 저장하지 않았다.
- 확인하지 못한 것: 수정 후 네 키의 지속 이동과 반대 방향 이동, 키를 놓은 뒤 안정성, 관 경계 및 손끼리 충돌은 통과하지 못했다. Quest 3S 검증도 하지 않았다.
- 다음 할 일: 후속 제한점 계측에서 실제로 이동을 자르는 손/팔 포인트를 먼저 확인하고, 그 결과로 경계 알고리즘을 수정한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서, `docs/VR_CHECKLIST.md`.

## 2026-11-21 — 단계 2 보완: 손 상하 키 재검증 실패 진단

- 상태: [PC 증상 재현] / [진단 코드 컴파일 완료] / [근본 원인 추가 진단 중] / [VR 검증 필요]
- 확인 결과: 사용자가 수정 후 Play에서 Q/E와 쉼표/마침표를 눌러도 해당 손이 한 번만 조금 이동하고, 같은 키를 다시 눌러도 추가 이동하지 않는다고 보고했다. 이전 경계 보정 수정은 문제를 해결하지 못했다.
- 한 일: 원인을 입력 누적 중단 또는 위치 적용 이후 포즈 덮어쓰기로 분리하기 위해 `PcSimulatorHandControls`에 0.5초 간격의 임시 로그를 추가했다. 키 폴링과 오프셋 전후값, 위치 프로세서의 입력/출력, LateUpdate·VirtualGrasp 단계의 경계 적용 전후, 렌더 직전 손목 위치를 비교한다. 이 단계에서는 동작을 변경하지 않았다.
- 확인 결과: 임시 진단 코드의 Unity 재컴파일을 통과했고 컴파일 오류는 0건이다. 재컴파일 전후 Git 상태는 동일하며 Play는 시작하지 않았다.
- 확인하지 못한 것: 새 Play 진단은 실행하지 않았다. 근본 원인은 추가 확인이 필요하다.
- 다음 할 일: 사용자 승인 후 Play를 시작하고 Game 뷰 포커스에서 Q, E, 쉼표, 마침표를 각각 1초 이상 유지해 로그를 수집한다. 입력 누적과 최종 위치 중 처음으로 정체되는 단계를 특정한 뒤 임시 로그를 제거하고 최소 수정한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서, `docs/VR_CHECKLIST.md`.

## 2026-11-21 — 단계 2 보완: PC 손 상하 이동 경계 보정 수정

- 상태: [PC 컴파일 확인 완료] / [PC 키 입력 확인 필요] / [VR 검증 필요]
- 근본 원인: Q/E와 쉼표/마침표 입력 및 로컬 Y 이동량은 정상 수신됐다. 하지만 손 위치를 매 적용 단계마다 관 경계로 제한하면서 `movementOffset`을 다시 기록하고 있었다. 새 추적 포즈, 충돌 재적용, VirtualGrasp 후처리가 서로 다른 기준 포즈를 쓰므로 경계 보정이 누적 입력을 덮어써 상하 이동량을 상쇄했다. 정밀 로그에서 손 충돌 보정은 0이었다.
- 한 일: 경계 제한 결과를 입력 오프셋에 반영하는 시점을 새 PC 시뮬레이터 포즈가 있는 `LateUpdate.AfterMovement` 단계로 제한했다. 충돌 후 재적용과 `VG_Controller.OnPostUpdate`는 최종 손 위치만 제한하고 입력 오프셋은 덮어쓰지 않도록 분리했다. 원인 확인에만 사용한 임시 진단 로그를 제거했다.
- 확인 결과: Play 중 포커스된 Game 뷰에서 네 키가 해당 손의 로컬 Y 입력으로 들어오고 이동 오프셋이 프레임별로 변하는 것을 확인했다. 동일 프레임의 관 경계 보정이 오프셋을 되쓰기 전에는 입력량을 상쇄하는 경로가 확인됐다. 수정 후 Unity 재컴파일을 통과했고 컴파일 오류는 0건이다. Play 모드는 정지 상태이며 씬은 저장하지 않았다.
- 확인하지 못한 것: 수정 후 실제 PC 화면에서 키 홀드 이동, 정지 안정성, 관 경계 및 손끼리 충돌을 확인하지 않았다. Quest 3S는 테스트하지 않았다.
- 다음 할 일: 사용자 승인 후 Unity 재컴파일을 수행하고, PC Play에서 Q/E와 쉼표/마침표를 각각 홀드해 해당 손만 연속 이동하는지 확인한다. 경계와 양손 접촉을 확인한 뒤 Quest 3S에서 실제 추적을 별도 검증한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서, `docs/VR_CHECKLIST.md`.

## 2026-11-21 — 단계 2 보완: VirtualGrasp 포즈 갱신 후 PC 오프셋 적용

- 상태: [PC 재검증 필요] / [VR 검증 필요]
- 진단: LateUpdate 보정만으로는 VirtualGrasp의 프레임별 손 포즈 갱신 뒤에도 키 오프셋이 남는지 보장하지 못했다.
- 한 일: `PcSimulatorHandControls`가 `VG_Controller.OnPostUpdate`에 구독해 VirtualGrasp 포즈 갱신 직후 PC 이동·충돌 오프셋을 다시 합성한다. 컴포넌트 비활성화 시 구독을 해제하며 실제 XR HMD가 활성인 경우 콜백을 건너뛴다.
- 확인 결과: Unity 재컴파일 완료, 컴파일 오류 0건이다. Play는 시작하지 않았다.
- 확인하지 못한 것: 실제 키 홀드로 지속 이동하는지와 Quest 3S 추적은 아직 확인하지 않았다.
- 다음 할 일: 재컴파일 후 PC에서 Q/E와 쉼표/마침표를 누른 동안 해당 손이 계속 움직이고 놓으면 멈추는지 확인한다. 이후 경계·양손 충돌과 VR 컨트롤러 추적을 확인한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서, `docs/VR_CHECKLIST.md`.

## 2026-11-21 — 단계 2 보완: PC 손 포즈 덮어쓰기 방지

- 상태: [PC 컴파일 확인 완료] / [PC 키 재검증 필요] / [VR 검증 필요]
- 진단: `ControllerHandPoseBridge`가 에디터에서 `XRSettings.isDeviceActive`만 확인하고 `LateUpdate` 및 `Application.onBeforeRender`에서 손목을 다시 설정하고 있었다. PC에서 OpenXR/시뮬레이터가 활성화되면 키로 이동한 포즈를 덮어쓸 수 있다.
- 한 일: PC 입력과 VR 브리지가 같은 `PcSimulatorHandControls.IsPhysicalXRDeviceActive()` 판정을 사용하도록 연결했다. 실제 XR HMD가 감지된 에디터 세션에서만 VR 브리지를 실행하고, 가상 HMD만 있는 PC 시뮬레이터에서는 브리지가 손 포즈를 덮어쓰지 않는다. 플레이어 빌드의 VR 브리지 경로는 유지했다.
- 확인 결과: Unity 재컴파일 완료, 컴파일 실패 0건이다. Play는 시작하지 않았고 씬은 저장하지 않았다.
- 확인하지 못한 것: 실제 키보드 홀드 중 손이 지속 이동하는지, Quest 3S에서 브리지가 실제 컨트롤러 포즈를 유지하는지는 재확인이 필요하다.
- 다음 할 일: PC Play에서 Q/E와 쉼표/마침표를 각각 1초간 누르고 손별 지속 이동을 확인한다. 이후 Quest 3S에서 실제 컨트롤러 추적과 PC 처리 미개입을 확인한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, `Assets/Scripts/ControllerHandPoseBridge.cs`, 이 문서, `docs/VR_CHECKLIST.md`.

## 2026-11-21 — 단계 2 보완: 수직 키 홀드 이동 갱신

- 상태: [PC 재검증 필요] / [VR 검증 필요]
- 한 일: PC 테스트에서 Q/E와 쉼표/마침표가 살짝 움직인 뒤 멈춘다는 보고를 반영했다. 추적 포즈 프로세서는 기준 포즈만 제한하고, PC 키 이동 및 충돌 보정 오프셋을 `LateUpdate`에서 매 프레임 손목 앵커에 합성하도록 바꿨다. 이전에 적용한 오프셋을 분리해 누적 이동을 막고, 실제 XR 입력으로 전환되거나 컴포넌트가 비활성화될 때 PC 보정 위치를 복원한다.
- 확인 결과: Unity 6000.3.10f1에서 스크립트 재컴파일 완료, 컴파일 오류 0건이다. Play는 시작하지 않았고 활성 시제품 씬은 dirty가 아니다.
- 확인하지 못한 것: Q/E와 쉼표/마침표를 실제 키보드로 누르는 동안 지속 이동하는지, 경계/양손 충돌이 유지되는지 확인하지 않았다. Quest 3S 검증도 하지 않았다.
- 다음 할 일: PC Play에서 네 키를 각각 1초간 눌러 해당 손의 지속적인 위아래 이동, 놓은 뒤 정지, 반대 방향 키 동작을 확인한다. 이어 관 경계와 양손 접촉을 확인하고 Quest 3S에서 실제 추적을 검증한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서, `docs/VR_CHECKLIST.md`.

## 2026-11-21 — 단계 2 보완: InputDevice 모호성 컴파일 오류

- 상태: [PC 컴파일 확인 완료] / [VR 검증 필요]
- 한 일: `PcSimulatorHandControls.IsPhysicalXRDeviceActive()`의 열거 변수 형식을 `UnityEngine.InputSystem.InputDevice`로 명시해 `UnityEngine.XR.InputDevice`와의 CS0104 모호성을 없앴다.
- 확인 결과: Unity 6000.3.10f1에서 스크립트 재컴파일 완료, 컴파일 실패 없음, Console의 현재 오류 수 0이다. 편집기는 정지 상태이며 활성 시제품 씬은 dirty가 아니다. 기존 `ActionBasedController` 사용 중단 경고 4건은 남아 있지만 컴파일을 막지 않는 경고다.
- 확인하지 못한 것: 이번 단계에서는 Play 모드의 입력 동작과 Quest 3S를 확인하지 않았다.
- 다음 할 일: PC Play에서 키 입력 동작을 별도로 검증하고, Quest 3S의 실제 컨트롤러 추적을 확인한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서, `docs/VR_CHECKLIST.md`.

## 2026-11-21 — PC 손 세로 키와 XR 시뮬레이터 입력 분리

- 상태: [PC 입력 동작 확인 필요] / [VR 검증 필요]
- 한 일: `PcSimulatorHandControls`의 PC/실제 HMD 판정을 만들고 `ControllerHandPoseBridge`와 공유했다. PC에서는 가상 HMD가 입력을 덮어쓰지 않게 하고 실제 HMD가 감지되면 PC 처리를 중지한다. PC 키가 켜져 있을 동안 XR Device Simulator의 기본 X/Y/Z 이동 액션 및 Q/E가 포함된 Resting Hand Axis 2D 액션을 잠시 해제하고 종료 시 원래 참조를 복구한다.
- 진단 근거: Game 뷰에 포커스를 둔 짧은 테스트에서 E 입력 중 양손이 함께 화면 위쪽으로 이동했고 Q의 반대 이동은 확인되지 않았다. XR Device Simulator 기본 액션 파일에서 Q/E가 Keyboard Y Translate와 Resting Hand Axis 2D에 연결된 것을 확인했다. 테스트 종료 후 Play는 정지했고 시제품 씬은 저장하지 않았다.
- 확인하지 못한 것: Unity CLI의 키 입력 주입으로는 Q/E 및 ,/.의 지속 이동이나 손별 분리를 재현하지 못했다. 이 입력 경로가 실제 키보드 홀드와 동일한지 확인할 수 없어 PC 입력 수정 완료로 판정하지 않는다. Game 뷰 포커스를 둔 Play는 정지했고 시제품 씬은 dirty가 아니다. Quest 3S/Link 입력도 미확인이다.
- 다음 할 일: 사용자가 에디터 Game 뷰에 직접 포커스를 둔 뒤 Q, E, 쉼표, 마침표를 각각 1초간 눌러 손별 지속 이동과 반대 방향 동작을 확인한다. 변화가 없으면 그 결과를 기준으로 입력 경로를 다시 추적한다. 이후 Quest 3S에서 실제 컨트롤러 입력을 확인한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서, `docs/VR_CHECKLIST.md`.

## 2026-11-21 — 월드 축 시제품 카메라·손 루트 및 PC 입력 확인

- 상태: [PC 양방향 입력·시점 회전 확인] / [PC 관 경계·손/시점 분리 검증 필요] / [VR 검증 필요]
- 한 일: 기존 `SampleScene`을 보존하고 시제품 사본에서만 `/Box`와 `/XRRig/Camera Offset/ReplayBaseLinePhysicalHand_BURIED`의 회전을 X축 90도에서 0도로 바꿨다. Play 확인에서 카메라와 손 리그가 관 아래로 벗어나 있어, 승인 후 손 리그 루트 위치를 로컬 `(0, 0, 0.25)`로 조정했다. 위치·회전·스케일을 다시 조회하고 시제품 씬을 저장했다.
- PC 확인: Play 시작 화면에서 관 내부와 양손을 확인했다. D/W/E와 →/↑/`.`를 각각 약 0.32초, A/S/Q와 ←/↓/`,`를 각각 약 0.24초 입력했다. 캡처에서 입력한 손의 화면상 위치 변화가 보였다. Box와 손 리그의 회전이 0도이므로 코드의 축 기준은 월드 X(좌우), Z(관 길이), Y(높이)다. Game 뷰에서 마우스 이동에 따른 시점 회전도 보였고 해당 캡처에서 외부 하늘은 노출되지 않았다. Play는 정지했고 씬은 dirty 상태가 아니다.
- 확인하지 못한 것: 화면 캡처만으로 변위 수치나 회전 중 손의 월드 위치 고정 여부는 계측하지 못했다. D를 1.8초 유지했을 때 왼손이 화면 오른쪽 가장자리에서 크게 보이고 일부 가려져 관 경계에서 안전하게 멈추는지 판정할 수 없었다. 경계 제한, 시점 최대각에서의 외부 노출, 손/시점 분리는 PC에서 추가 확인이 필요하다. 긴 Play는 산소 소진으로 암전될 수 있으므로 검증을 짧게 유지한다. 현재 컴파일 실패·Console 오류·경고는 0건이다. 이전 실행에서 발생한 VirtualGrasp 샘플 grasp DB 저장 경고와 진단용 조회 오류 기록은 이전 Console 이력이다.
- 다음 할 일: 관 경계와 손/시점 분리를 짧은 PC 세션에서 확인한다. 원본 씬은 건드리지 않는다. PC 기준을 통과한 뒤 Quest 3S를 검증한다.
- 변경 파일: `Assets/Scenes/SampleScene_WorldFramePrototype.unity`와 해당 `.meta`, `docs/VR_CHECKLIST.md`, 이 문서.

## 2026-11-21 — PC 손 이동을 관 축에 맞춤

- 상태: [PC 컴파일 완료·초기 화면 확인] / [PC 축·연속 이동 검증 필요] / [VR 검증 필요]
- 한 일: `Box`가 X축 90도 회전되어 있고 BoxCollider의 로컬 Y/Z 크기가 각각 0.5/2.2인 것을 확인했다. 이동 입력은 `Box.right`를 좌우, `Box.forward`를 관 길이, `Box.up`을 관 내부 위아래 축으로 사용하도록 수정했다. 기존에는 관 길이에 `Box.up`, 위아래에 월드 `Vector3.up`을 사용해 짧은 축을 관 길이로 취급하고 있었다.
- PC 확인: Unity `6000.3.10f1` 재컴파일이 성공했고 컴파일 오류는 0건이다. Play 화면에서 양손이 관 내부에 보였다. W를 한 번 짧게 입력했을 때 손목 로컬 좌표가 미세하게 변했지만 화면상 이동 방향·연속 이동은 판정하지 못했다. 도구로 키를 누른 채 유지할 수 없어 실제 지속 입력 검증은 남아 있다. Play는 정지했고 씬은 dirty 상태가 아니다.
- 확인하지 못한 것: W/S·↑/↓가 관 길이로, Q/E·,/.(쉼표/마침표)가 관 내부 위아래로 움직이는지, 키 해제·재입력·반대 방향과 경계 제한, 떨림, Quest 3S는 미확인이다. 컴파일 시 기존 미추적 `ControllerHandPoseBridge.cs`에서 `ActionBasedController` 폐기 예정 API 경고 4건이 출력됐다.
- 다음 할 일: Unity Game 뷰에서 W/S·↑/↓를 누른 상태로 관 길이 이동을, Q/E·,/.(쉼표/마침표)를 누른 상태로 내부 위아래 이동을 각각 확인한다. 해제·재입력·반대 방향, 관 경계와 정지 상태 떨림도 확인한다. Quest 3S에서 실제 컨트롤러 추적이 유지되는지 별도로 검증한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, `docs/VR_CHECKLIST.md`, 이 문서.

## 2026-11-21 — PC 손 지속 이동 오프셋 분리

- 상태: [PC 컴파일·이동 검증 필요] / [VR 검증 필요]
- 한 일: 키보드 이동 오프셋과 양손 충돌 보정 오프셋을 분리했다. 위치 프로세서는 두 오프셋을 합산해 손 포즈를 계산하고, 관 경계에 막힌 경우 키보드 이동량만 유효 위치로 보정한다. 충돌 보정이 키보드 입력을 덮어쓰지 않도록 했다. V 초기화는 두 종류의 오프셋을 함께 초기화한다.
- 확인하지 못한 것: Unity 재컴파일과 PC Play에서 키를 누르고 있는 동안 손 이동이 지속되는지, 키를 놓은 뒤 멈추는지, 경계·양손 충돌·떨림이 유지되는지 확인하지 않았다. Quest 3S는 미확인이다.
- 다음 할 일: 컴파일 후 왼손 W/S 및 오른손 ,/.를 누른 채 이동, 해제, 재입력, 반대 방향 입력을 각각 확인한다. 관 경계에서 막힘과 키 입력 지속성도 확인한 뒤 Quest 3S에서 PC 전용 입력이 개입하지 않는지 검증한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, `docs/VR_CHECKLIST.md`, 이 문서.

## 2026-11-21 — PC 손 좌표 기준 및 3축 키 수정

- 상태: [PC 컴파일 완료·초기 화면 확인] / [PC 키 이동 검증 필요] / [VR 검증 필요]
- 한 일: VirtualGrasp 컨트롤러 프로필이 위치 입력 원점으로 `XRRig`를 사용하지만 PC 입력 처리에서 `InputManager` Transform을 기준으로 삼던 불일치를 수정했다. 앵커 초기 위치, XR 시뮬레이터 좌표의 월드 변환, 제한된 위치의 입력 좌표 반환을 모두 `XRRig` 기준으로 통일했다. 왼손 키는 A/D 좌우, W/S 관 길이 방향, Q/E 위아래로 다시 배치했다. 오른손은 좌우·길이 방향 화살표와 ,/. 위아래를 유지한다.
- PC 확인: Unity `6000.3.10f1` 재컴파일이 실패 없이 완료됐고 컴파일 오류는 0건이다. Play 화면에서 양손이 관 내부에 보이는 것을 확인했다. 첫 확인 세션에서 화면이 암전되어 Play를 정지한 뒤 짧게 재시작했고, 최종 종료 후에도 `SampleScene`은 dirty가 아니다. 기존 추적 기준선 밖의 Git 파일 변경은 발생하지 않았다.
- 확인하지 못한 것: 컴파일 때 기존 미추적 `ControllerHandPoseBridge.cs`의 `ActionBasedController` 폐기 예정 API 경고 4건이 출력됐다. 키 입력 도구가 순간 누름만 전달해 왼손 A/D·W/S·Q/E와 오른손 방향키·,/. 이동, 관 경계, 떨림을 실제로 판정하지 못했다. 양손 시작 위치는 관 안에서 확인했지만 경계 이동 검증은 미완료다. Quest 3S는 미확인이다.
- 다음 할 일: Unity Game 뷰에 포커스를 두고 키를 실제로 누른 상태로 각 축과 관 경계를 확인한다. 정지/이동 중 떨림을 확인하고, Quest 세션에서 별도 추적 검증한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, `docs/VR_CHECKLIST.md`, 이 문서.

## 2026-11-21 — PC 손 입력 단일 갱신 경로 및 키 재배치

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 한 일: 왼손 이동을 A/D 좌우, W/S 월드 상하, Q/E 관 길이 방향으로 재배치했다. PC 제어가 XR 위치 입력 프로세서와 LateUpdate에서 같은 손목 위치를 모두 쓰던 중복 경로를 제거하고, VirtualGrasp가 처리하는 XR 위치 입력만 손목 위치의 기준으로 사용한다. 관 경계와 양손 충돌은 다음 위치 입력에 반영할 오프셋으로 계산한다. 손목 회전 입력이 중립일 때 원래 회전을 반복해서 덮어쓰지 않도록 했다.
- 확인하지 못한 것: 재컴파일과 PC Play에서 정지 상태 및 이동 중 떨림이 사라졌는지, 양손 충돌·관 경계 보정이 유지되는지 확인하지 않았다. Quest 3S도 미확인이다.
- 다음 할 일: 컴파일 후 왼손 A/D·W/S·Q/E와 오른손 방향키·,/./를 각각 확인한다. 입력을 놓은 정지 상태와 이동 중 손 떨림, 접촉 및 관 경계를 시험하고 결과를 기록한다. Quest 3S에서 컨트롤러 추적과 손목 방향을 별도 확인한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, `docs/VR_CHECKLIST.md`, 이 문서.

## 2026-11-21 — PC 손 상하 입력 및 떨림 보정

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 한 일: Box가 X축으로 90도 회전되어 관의 로컬 Y가 월드 상하가 아니라 관 길이 방향인 것을 확인했다. 손 이동 입력을 월드의 좌우·상하와 관 길이 축으로 구성한 뒤 Box 로컬 좌표로 변환해 Q/E와 `,/.`가 실제 상하 이동을 하도록 수정했다. 손가락 캡슐 충돌은 프록시 쌍마다 순서대로 손을 밀던 방식을 겹침 방향을 모아 프레임별 반복 보정하는 방식으로 바꾸고, 경계 및 충돌 보정 위치를 이동 오프셋에 유지한다.
- 확인하지 못한 것: 재컴파일과 PC Play에서 상하 입력 및 떨림이 해결됐는지 확인하지 않았다. Unity Play 점검 중 산소 고갈로 화면이 암전되어 입력 동작 판정에 사용할 수 없었다. VR 런타임도 미확인이다.
- 다음 할 일: 새 코드 재컴파일 후 짧은 PC Play에서 Q/E와 `,/.`의 상하 방향, 정지 상태의 떨림, 양손 접촉 시 지속 충돌 보정, 관 경계 동작을 확인한다. Quest 3S는 별도 확인한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, `docs/VR_CHECKLIST.md`, 이 문서.

## 2026-11-21 — PC 오른손 높이/roll 키 변경

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 한 일: PC 시뮬레이터에서 오른손의 위아래 이동과 `Right Shift` 회전 모드의 roll 입력을 Page Down/Page Up 대신 ,/. (쉼표/마침표)로 변경했다. 오른손 좌우·앞뒤 이동은 방향키를 유지했다. VR 검증 체크리스트의 입력표와 PC 확인 순서도 새 키에 맞췄다.
- 확인하지 못한 것: Unity 재컴파일과 PC Play에서 새 입력의 인식, 방향 및 기존 키 충돌 여부를 확인하지 않았다. VR 기기는 이번 변경 대상이 아니지만 별도 Quest 입력 검증은 미실시 상태다.
- 다음 할 일: PC Play에서 `,`를 눌러 오른손 아래 이동 및 roll 음의 방향, `.`을 눌러 위 이동 및 roll 양의 방향을 확인한다. 방향키와 조합 입력도 확인한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, `docs/VR_CHECKLIST.md`, 이 문서.

## 2026-11-21 — PC 손 3축 이동과 손목 회전 입력

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 한 일: PC 시뮬레이터에서 왼손 WASD와 Q/E, 오른손 방향키와 Page Up/Down으로 좌우·길이·높이 방향을 조작하도록 했다. Right Shift를 누르면 같은 키 조합이 손목 pitch/yaw/roll 회전으로 바뀐다. 속도·회전 부드러움·손목 회전 한계는 Inspector 값으로 노출했다. 기존 마우스 시점과 손 입력은 분리 유지한다. PC 제어 중 XR Device Simulator의 기본 X/Y/Z 키보드 이동 액션을 임시 해제하고, 컴포넌트 종료 때 원래 참조를 복원하도록 했다. V 초기화에 손목 회전 초기화도 포함했다.
- 확인하지 못한 것: PC Play에서 상하 이동, 회전 방향, 손목 제한, 관 경계 보정, 마우스와 동시 입력을 실제 키보드로 확인하지 않았다. Quest 3S는 PC 전용 입력 코드 범위 밖이라 VR 확인도 하지 않았다.
- 다음 할 일: `docs/VR_CHECKLIST.md`의 PC 키보드 입력 순서로 두 손의 세 축 이동·회전을 확인하고 키 충돌, 벽 통과, 포즈 복귀를 기록한다. Quest 3S에서는 기존 컨트롤러 손 추적이 유지되는지만 별도 확인한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-21 — 손 관통 및 시점 연동 보정

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 한 일: PC 손 좌표에서 카메라 앞 거리와 화면 여백으로 손목을 움직이던 보정을 제거했다. 이 계산이 마우스 시점 회전에 따라 손 위치를 바꾸던 원인이었다. 기존 손가락/손바닥 뼈 캡슐을 사용해 손목, 팔꿈치-손목 구간, 손가락 뼈 끝점과 반경이 관 BoxCollider 경계 여유 안에 들도록 보정하고 추가 손 경계 여유와 팔뚝 반경을 Inspector 값으로 노출했다. 회전 기본 및 씬 저장 범위를 좌우 ±45°, 상하 ±35°로 조정했다.
- 확인하지 못한 것: PC Play에서 관 벽 통과가 사라졌는지, 시점 회전 중 손 위치가 고정되는지, 넓힌 회전 범위가 덮개와 관 모서리를 보여주는지 확인하지 않았다. Quest 3S에서 실제 손/머리 추적과 어깨 범위 체감도 미확인이다.
- 다음 할 일: PC Play에서 벽 통과, 시점 회전 중 손 위치 고정, 덮개·모서리 시야와 새 회전 한계를 확인하고, 결과를 Quest 3S에서 검증한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-21 — PC 시야 클리핑 및 손 화면 안전 범위 보정

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 한 일: `PcSimulatorHandControls`에 PC Play 중 카메라 근접 클리핑을 0.05m로 낮추고 종료 시 시작값으로 복원하는 처리를 추가했다. 시뮬레이터 손목은 카메라 앞 최소 거리 0.45m와 화면 가장자리 여백 0.12를 적용한 뒤 관 경계 안에 제한하도록 했다. 값은 Inspector에서 조절한다. `SampleScene`의 Main Camera Near Clip Plane을 0.05m로 저장하고, `/Box/CoffinInteriorCover` 안쪽 면을 추가해 기존 목재 재질 및 충돌체를 연결했다. PC 시점 회전 중심, 기존 손 충돌 보정, 플레이어 이동 금지는 유지했다.
- 확인하지 못한 것: PC Play를 시작하지 않아 카메라 회전 중 외부 노출, 손 화면 위치, 가까운 메시 클리핑 및 양손 접촉 보정을 육안 검증하지 않았다. Unity 상태 조회는 대기·컴파일 중 아님으로 확인했지만 새 스크립트의 컴파일 결과는 별도 확인이 필요하다. Quest 3S 검증도 하지 않았다.
- 다음 할 일: PC Play에서 외부 노출·손 화면 여백·클리핑·씬 복구를 확인한다. 이후 Quest 3S에서 실제 헤드 회전과 컨트롤러 추적, 내부 패널 표시를 검증한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-21 — PC 마우스 시점 회전 보정

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 한 일: `PcSimulatorHandControls`에서 마우스 회전을 카메라의 추적 Transform에 직접 쓰지 않도록 런타임 회전 중심을 추가했다. 추적 카메라의 부모에서 시점만 회전시켜 XRI 추적 업데이트가 PC 마우스 회전을 덮지 않게 하고, 좌우/상하 각도 제한과 Inspector 조정 가능한 부드러운 회전을 적용한다. 클릭으로 커서를 다시 잠그고 Escape로 해제한다. 마우스 입력은 카메라 위치를 이동시키지 않는다. Play 종료 시 임시 회전 중심을 제거하고 카메라 부모·위치·회전을 복원한다. 씬 YAML은 수정하지 않았다.
- 확인하지 못한 것: 마우스 입력 전달, 회전 제한, 관 외부 시야 노출, 포커스 복귀 및 Play 종료 후 원상 복구를 PC Play에서 확인하지 않았다. 실제 Quest 머리 추적에는 이 에디터 전용 제어가 적용되지 않는다.
- 다음 할 일: PC Game 뷰에 포커스를 둔 뒤 마우스 회전을 확인하고, 각도 끝과 시야 가림, Escape/클릭 재포커스, Play 종료 후 씬 dirty 여부를 점검한다. 양손 접촉 방향 보정도 같은 PC 세션에서 재검증한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-21 — PC 양손 충돌 접촉 방향 유지 보정

- 상태: [PC 재검증 필요] / [VR 검증 필요]
- 한 일: 손 충돌 보정이 겹친 프레임의 최근접 방향만 사용해 손이 서로를 지나 반대편에서 분리될 수 있던 문제를 보완했다. 이전 프레임의 좌우 손목 분리 방향을 저장하고, 손목 순서가 뒤집힌 상태에서 캡슐이 겹치면 이전 방향으로 되밀어 원래 좌우 관계를 유지한다. 복구 파일은 보존했고 씬·프리팹은 수정하지 않았다.
- 확인하지 못한 것: Unity에서 재컴파일 상태를 확인하지 않았고, PC Play에서 손 접촉·떨림·경계 상호작용도 재검증하지 않았다. Quest 3S 검증은 미완료다.
- 다음 할 일: PC Game 뷰에 포커스를 둔 상태에서 양손을 맞대고 계속 밀어 좌우 위치가 바뀌지 않는지 확인한다. 두 손이 떨어질 때 자연스럽게 다시 각자 움직이는지와 관 경계에서 떨림이 없는지도 확인한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-21 — PC 시뮬레이터 양손 충돌 1차 구현

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 한 일: `PcSimulatorHandControls`에 PC 에디터 전용 손 충돌 보정을 추가했다. 기존 손 뼈에서 손바닥 폭과 손가락 마디를 선분 캡슐 프록시로 구성하고, 프록시 겹침을 반복 보정한 뒤 각 손목을 기존 BoxCollider 경계 안에 다시 제한한다. 손바닥/손가락 반경과 보정 반복 횟수는 Inspector에서 조절하도록 노출했다. 씬, 프리팹, SDK 원본은 수정하지 않았다.
- 확인한 것: Unity 에디터에서 Play 진입·정지 후 씬은 dirty 상태가 아니다. 에디터 상태는 ready이고 컴파일 실패 플래그가 없다. Unity CLI 키 입력 시뮬레이션은 `Wrist_L` 위치를 움직이지 않아 손 접촉 동작은 확인하지 못했다.
- 확인하지 못한 것: PC에서 실제 키보드 입력으로 손이 움직일 때 손바닥·손가락 접촉, 관 경계에서의 겹침 보정, 튐/떨림을 확인하지 않았다. Quest 3S는 사용할 수 없어 VR 동작도 확인하지 않았다.
- 다음 할 일: Game 뷰에 포커스를 둔 PC Play에서 양손을 각각 이동해 맞대고, 손을 고정한 채 다른 손을 밀며 충돌 반경과 경계 동작을 확인한다. 결과에 따라 Inspector 수치를 조정하고, 이후 Quest에서 별도 검증한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-19 — 작업 인수인계 준비

- 상태: [PC 검증 완료] / [VR 검증 필요]
- 한 일: 다른 PC에서 이어 작업할 수 있도록 현재 Unity 버전, 브랜치와 작업 트리 주의사항, 미커밋·미추적 파일, 완료 범위, PC/VR 확인 결과, 복사 및 재개 절차를 `docs/HANDOFF.md`에 기록했다. 씬은 저장하지 않았고 기존 변경·복구 파일을 보존 대상으로 명시했다.
- 확인하지 못한 것: 다른 PC에서 패키지 임포트와 Unity 재임포트가 완료된 뒤의 상태, 실제 Quest 3S 컨트롤러 포즈와 손 메시 추적은 확인하지 않았다.
- 다음 할 일: 다른 PC에서 `git status`와 Unity 컴파일 상태를 확인한 뒤 PC 기준선을 반복하고, Quest 세션에서 OpenXR 입력 포즈부터 검증한다.
- 변경 파일: `docs/HANDOFF.md`, 이 문서.

## 2026-11-19 — 최적화 1단계: 로그·PC/VR 입력 경로 분리

- 상태: [PC 경로 확인] / [VR 검증 필요]
- 한 일: `OxygenManager`의 매 프레임 로그를 기본 비활성화하고 Inspector에 개발용 로그 여부와 주기를 노출했다. 기존 산소 값과 이벤트 연결은 유지했다. `ControllerHandPoseBridge`는 에디터에서 실제 XR 장치가 활성화된 경우에만 실행하도록 분리해 PC에서는 `PcSimulatorHandControls`, VR에서는 XR 브리지가 포즈를 담당하게 했다. 기존 씬·프리팹·SDK 원본은 수정하지 않았다.
- 확인한 것: 새 필드 `enableDebugLogging=false`, `debugLogInterval=1`이 로드됐다. PC Play에서 `D` 입력으로 왼쪽 컨트롤러가 이동하고 `UpArrow` 입력으로 오른쪽 컨트롤러와 `Wrist_R`가 이동했다. 산소 로그는 매 프레임 증가하지 않았다. Unity 컴파일 실패가 없고 Play는 정지 상태다.
- 확인하지 못한 것: Quest에서 손 깜빡임·중복 표시·컨트롤러 포즈가 실제로 개선됐는지는 아직 확인하지 않았다. Unity가 SampleScene을 dirty 상태로 보고해 씬은 저장하지 않았다.
- 다음 할 일: Quest 세션에서 XR 브리지 경로와 손 표시를 확인한 뒤, 필요하면 브리지 검색과 렌더러 컬링을 추가 최적화한다.
- 변경 파일: `Assets/Scripts/OxygenManager.cs`, `Assets/Scripts/ControllerHandPoseBridge.cs`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-19 — 최적화 준비: 기준선 측정

- 상태: [PC 기준선 확인 완료] / [VR 검증 필요]
- 한 일: Unity 상태, Console, 활성 씬 손 렌더러 수, XR Device Simulator, PC/VR 입력 컴포넌트, 산소 설정과 저장소 규모를 측정해 `docs/OPTIMIZATION_BASELINE.md`에 기록했다. `Assets/Samples`는 약 11.8 MB, `Build_Prj`는 약 170.0 MB, VirtualGrasp SDK는 약 55.7 MB로 확인했다. `OxygenManager.Update()`의 매 프레임 로그와 손 포즈 갱신 경로 중복 가능성을 최적화 후보로 분류했다.
- 확인하지 못한 것: Play 또는 Quest 세션에서 CPU/GPU 프레임 시간과 실제 손 깜빡임 원인은 측정하지 않았다. Unity가 SampleScene을 dirty 상태로 보고해 씬은 저장하지 않았다.
- 다음 할 일: 로그·입력 실행 경로를 먼저 개발/VR 모드로 분리하고 PC Play와 Quest 검증으로 성능·손 표시 변화를 확인한다.
- 변경 파일: `docs/OPTIMIZATION_BASELINE.md`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-19 — 프로젝트 정리 2단계: 참조 검증

- 상태: [PC 확인 완료] / [VR 검증 필요]
- 한 일: 활성 씬·프로젝트 소유 프리팹·복구 씬·스크립트 GUID를 대조했다. `LighterController`는 활성 씬에는 없고 `_Recovery/0.unity`에서만 확인했다. `PhysicsHand`는 씬·프리팹·프로젝트 텍스트 참조를 확인하지 못했다. `SampleScene`이 PC 개발용 XR Device Simulator 프리팹과 XRI Default Input Actions를 참조하고, 프로젝트 핸드 Variant가 VirtualGrasp 샘플 원본 프리팹을 참조하는 것을 확인했다. `VG_Locomotion.cs.meta`는 GUID 없이 Git 충돌 마커만 남은 손상 후보로 확인했다. `Build_Prj`는 추적된 빌드 산출물이지만 프로젝트 에셋의 직접 참조는 확인하지 못했다.
- 확인하지 못한 것: 어떤 후보도 비활성화·삭제하지 않았다. `LighterController`, `PhysicsHand`, 샘플·빌드 파일의 삭제 안전성은 최종 기획과 저장소 정책 확인이 필요하다.
- 다음 할 일: 사용자 승인 후 삭제하지 않고 먼저 미사용 후보를 비활성화할지 결정한다. SDK 메타 파일은 원본 보존 방식을 먼저 정한다.
- 변경 파일: `docs/CLEANUP_CANDIDATES.md`, `docs/PROJECT_STRUCTURE.md`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-19 — 프로젝트 정리 1단계: 비파괴 구조 문서화

- 상태: [PC 확인 완료] / [VR 검증 필요]
- 한 일: 활성 `SampleScene`의 런타임 계층, 프로젝트 스크립트 역할, XR·VirtualGrasp 구성과 보존 영역을 `docs/PROJECT_STRUCTURE.md`에 기록했다. 미사용 의심 스크립트, SDK·샘플·빌드 산출물, 복구 씬, 손상 후보 메타 파일의 참조 상태와 다음 확인 절차를 `docs/CLEANUP_CANDIDATES.md`에 기록했다.
- 확인하지 못한 것: 후보 파일을 비활성화하거나 삭제하지 않았으므로 실제 삭제 안전성은 아직 판정하지 않았다. VR 손 추적 문제도 이번 단계에서는 변경하지 않았다.
- 다음 할 일: 후보별 씬·프리팹·스크립트·패키지 참조를 검사하고, 사용자 승인 후 비활성화 검증을 진행한다.
- 변경 파일: `docs/PROJECT_STRUCTURE.md`, `docs/CLEANUP_CANDIDATES.md`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-19 — 단계 2 보완: Standalone XR 자동 초기화

- 상태: [PC 설정 확인 완료] / [VR 검증 필요]
- 한 일: `Assets/XR/XRGeneralSettingsPerBuildTarget.asset`의 Standalone Providers에서 `m_AutomaticLoading`과 `m_AutomaticRunning`을 켰다. Android Providers와 OpenXR Loader 참조는 변경하지 않았다.
- 확인하지 못한 것: Quest Link 세션에서 OpenXR이 실제로 컨트롤러 포즈를 제공하고 손 메시가 좌우 컨트롤러를 따라가는지는 아직 확인하지 않았다.
- 다음 할 일: Quest Link 또는 Air Link 상태에서 SampleScene을 Play하고 좌우 컨트롤러 포즈, 손 메시 좌우 대응, Console 오류를 확인한다.
- 변경 파일: `Assets/XR/XRGeneralSettingsPerBuildTarget.asset`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-19 — 단계 2 보완: 컨트롤러 포즈를 손 루트에 연결

- 상태: [PC 검증 완료] / [VR 검증 필요]
- 한 일: VirtualGrasp SDK 원본을 수정하지 않고 `ControllerHandPoseBridge`를 추가했다. 런타임에 생성되는 좌우 `ActionBasedController`를 검색해 초기 컨트롤러 포즈의 상대 위치와 회전 변화를 VirtualGrasp가 직접 갱신하는 손목보다 상위인 `Clavicle_L`/`Clavicle_R`에 적용한다. `LateUpdate`와 `Application.onBeforeRender`에서 적용해 렌더 직전에도 포즈를 보정한다. 브리지를 SampleScene의 `InputManager`에 연결하고 두 손 루트 Transform을 지정했다.
- PC 확인: Play 중 좌우 컨트롤러 런타임 오브젝트가 생성되는 것을 확인했다. PC 시뮬레이터 키 입력은 손목 앵커를 별도로 갱신하므로, 손 루트 브리지의 최종 동작은 Quest에서 확인해야 한다. 컴파일 실패는 없었고 Play 종료 후 씬은 dirty 상태가 아니었다.
- 확인하지 못한 것: 실제 Quest 3S에서 컨트롤러의 모든 위치·회전 추적이 자연스러운지, 좌우 손 메시가 헤드셋 화면에서 올바른 위치에 보이는지, 손가락·그립 상호작용과 함께 동작하는지는 확인하지 않았다.
- 다음 할 일: Quest 3S에서 좌우 컨트롤러를 각각 움직이고 회전해 손목·손 메시의 대응과 좌우 반전·튀는 현상을 확인한다. 문제가 없으면 이 항목을 [VR 검증 완료]로 갱신한다.
- 변경 파일: `Assets/Scripts/ControllerHandPoseBridge.cs`, `Assets/Scripts/ControllerHandPoseBridge.cs.meta`, `Assets/Scenes/SampleScene.unity`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-19 — 단계 2 보완: Quest OpenXR 추적 리그

- 상태: [PC 검증 완료] (Unity 컴파일 실패 없이 SampleScene Play 진입·정지 확인) / [VR 검증 필요]
- 한 일: Standalone XR Manager에 기존 OpenXR Loader를 연결하고 Standalone OpenXR Meta Quest Touch Plus 프로필을 활성화했다. Standalone의 `XRGeneralSettings.m_InitManagerOnStart`는 기존 설정이 `true`였다. SampleScene에 XRRig/XROrigin과 Camera Offset을 구성하고, 카메라가 손 프리팹 인스턴스 안에 있어 손 루트의 기존 좌표 회전을 유지하도록 프로젝트 소유 `ReplayBaseLinePhysicalHand_BURIED` 인스턴스를 Camera Offset 아래에 두었다. 기존 카메라를 XROrigin의 카메라로 지정하고 `TrackedPoseDriver`를 추가해 XRI 기본 입력 액션의 회전/Tracking State 참조를 연결했다. 카메라는 RotationOnly로 설정했으며 플레이어 이동은 추가하지 않았다. Play 진입 후 SampleScene 로딩과 정지를 확인했고, Play 실행 중 컴파일 실패 및 새 Console 오류는 없었다. 손목 Transform이 실행 중 갱신되는 것을 조회했다.
- 확인하지 못한 것: 실제 Quest 3S에서 OpenXR 영상이 BURIED 씬으로 나오는지, 헤드 회전 및 좌우 Touch Plus 컨트롤러가 손 메시와 각각 대응하는지 확인하지 않았다. PC에서는 XR Device Simulator의 컨트롤러 입력을 조작하지 않았으므로 손목 갱신을 실제 컨트롤러 추적 결과로 판정하지 않는다. Console 경고 2건은 집계됐지만 로그 버퍼가 넘쳐 문구를 확인하지 못했다. Play 후 씬은 dirty가 아니며 정지 상태다.
- 다음 할 일: Quest 3S 대여 세션에서 `docs/VR_CHECKLIST.md` 단계 2 보완 항목을 순서대로 수행해 카메라 회전, 왼손/오른손 각각의 컨트롤러 추적, Console 오류를 확인한다.
- 변경 파일: `Assets/Scenes/SampleScene.unity`, `Assets/XR/XRGeneralSettingsPerBuildTarget.asset`, `Assets/XR/Settings/OpenXRPackageSettings.asset`, 이 문서와 `docs/VR_CHECKLIST.md`. OpenXRPackageSettings는 Unity 자동 갱신 파일이다.

## 2026-11-15 — 단계 2: PC 시뮬레이터 손 입력과 경계

- 상태: [VR 검증 필요] (PC에서 양손 가시성과 좌우 키 분리는 확인, 손 시작 위치/벽 비접촉/전체 메시 경계는 추가 확인 필요)
- 한 일: `PcSimulatorHandControls`가 마우스로 Main Camera만 회전하게 하고 PC 시뮬레이터 기본 키보드 X/Z 이동 및 마우스 포즈 입력을 임시 분리한다. `PositionLeft/Right` 처리 시 `Wrist_L/Wrist_R` 시작 앵커를 기준으로 시뮬레이터 좌표를 보정하고 BoxCollider 로컬 좌표에서 손목 위치를 면마다 0.05 Unity 단위 여유로 제한한다. PC Play의 Game View에서 양손 메시가 나타났다. 누른 상태 캡처에서 W는 왼손만, UpArrow는 오른손만 움직이는 것을 확인했다. 카메라 로컬 위치 (0.02, 0.05, -1.20), 손 루트 위치 (-0.02, -0.36, -0.05)/회전 (90, 0, 0), GleechiRig 위치 (0, 0, -0.7)/회전 (-60, 0, 0), yaw ±25°/pitch ±80° 설정과 두 손목 앵커 참조를 저장했다. PC Play 동안에만 손 SkinnedMeshRenderer 경계를 BoxCollider 영역으로 확장하고 Update When Offscreen을 켜며, Play 종료 시 원래 bounds/설정을 복원한다. Play 종료 후 씬 dirty 표시 없이 정지 상태이며 Git 상태는 시작 기준선과 동일했다.
- 확인하지 못한 것: Transform 수치는 실행 중 유지되지만 화면상 시작 손 포즈가 의도한 위치와 일치하는지는 확인이 더 필요하다. W와 UpArrow 이동 후 손이 Game View에서 먼 쪽 끝벽에 매우 가까워 보였다. 스크립트는 손목 점을 제한하므로 손 메시 전체가 면마다 0.05 단위 여유 안에 유지되는지는 검증하지 않았다. 양손을 모든 방향 경계까지 이동하는 검사, 마우스 시점 회전 중 손 포즈 불변 확인, 기존 VG 버튼 입력, Quest 3S는 미확인이다. VG primary sensor origin 참조는 null이고 VG 컨트롤러 프로필 Origin 이름은 `XRRig`이나 씬에 해당 오브젝트가 없어 VR 좌표 경로도 확인 필요하다.
- 다음 할 일: PC Play에서 시작 직후 손 포즈와 BoxCollider 기준 위치를 대조하고, 각 방향으로 끝까지 이동해 손목 및 메시의 경계/벽 비접촉을 확인한다. 마우스 회전과 컨트롤러 액션 보존도 확인한다. VR 추적·버튼 입력은 Quest 3S에서 검증한다.
- 범위: VG SDK 원본, 원본 프리팹, VG 프로필, BoxCollider 크기, 라이터·불·연료는 수정하지 않았다. `VG_XRI_Actions`의 PositionLeft/PositionRight에만 PC용 처리기를 연결했다. 시작 손·카메라 Transform의 승인된 설정만 SampleScene에 저장했다.

## 2026-11-05 — 단계 1: 손 교체 준비

- 상태: [VR 검증 필요] (PC 확인은 아직 하지 않음)
- 한 일: Assets/Resources/VG_XRI_Actions.inputactions에 XRI Player 액션 맵을 추가했다. 좌우 손의 위치, 회전, 트리거, 그립, 햅틱 액션을 정의했다. VG_XRI_Entries의 리소스명은 VG_XRI_Actions, 액션 접두사는 Position, Rotation, Trigger, Grab, Haptics로 맞춘다.
- 확인하지 못한 것: Unity에서 InputActionAsset으로 가져오는지, VG_XRI_Entries 및 두 InputActionManager와 연결되는지, 좌우 손이 Quest 3S 컨트롤러를 따라가는지 확인하지 않았다.
- 다음 할 일: Standalone define을 추가하고 컴파일 상태를 확인한다. 사용자가 VG_XRI_Entries와 프로젝트 소유 Prefab Variant를 에디터에서 만들고, 두 InputActionManager 모두 VG_XRI_Actions를 첫 번째, 기존 XRI Default Input Actions를 두 번째로 연결한다. PC와 Quest 3S에서 양손 추적과 콘솔을 확인한다.
- 범위: SDK 파일·원본 프리팹·씬·Project Settings는 수정하지 않았다. 라이터/불, 연료, 시작 배치도 수정하지 않았다.

## 2026-11-21 — 다음 단계: 라이터 상호작용 코드 기반

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 한 일: `LighterInteractionController`에 좌/우 마우스 클릭, 손별 근접 판정, 토글 방식 잡기/놓기, 잡은 동안 손 렌더러만 숨기기, Rigidbody를 키네마틱으로 전환하는 흐름을 준비했다. 놓을 때 원래 손 렌더 상태와 물리 상태를 복원하고 잔류 속도를 제거한다. 자유 상태에서는 Inspector의 관 내부 `BoxCollider` 기준으로 라이터 바운드를 제한한다. `LighterGripPoseController`는 VirtualGrasp 갱신 후 Inspector에 지정한 손가락 관절에 파지 회전을 더한다. 기존 `LighterController`의 점화 광도와 산소(연료) 소모율을 Inspector 조정값으로 만들고 null 입력/조명 참조를 보호했다. PC 테스트의 오른쪽 클릭이 XR Device Simulator의 HMD 조작과 겹치지 않도록 시뮬레이터 입력을 PC 손 제어 활성 중에만 분리하고 종료 시 복원한다.
- PC 확인: Unity 6000.3.10f1에서 승인받은 재컴파일이 완료됐고 컴파일 오류는 없다. Console에는 기존 `ControllerHandPoseBridge.cs`의 ActionBasedController 폐기 경고 4건이 남아 있다. 현재 코드는 씬에 연결되지 않았으며 생성된 좌우 분리 프리팹도 실제 손 리그에 적용되지 않았다.
- 확인하지 못한 것: 실제 씬/프리팹 Inspector 연결, 라이터의 바닥 배치와 낙하, 관 내부 경계의 실제 치수 적합성, 손별 표시 전환·파지 포즈·마우스 동작은 아직 확인하지 않았다. 다음 할 일: 별도 씬 설정 단계에서 라이터 Rigidbody/Collider, 내부 BoxCollider, 좌우 손 앵커·분리 렌더러·파지 관절을 연결한다. PC에서 왼손/오른손 각각의 접근·잡기·이동·놓기·경계 동작을 확인하고 Quest 3S에서 파지 포즈와 추적을 검증한다.
- 변경 파일: `Assets/Scripts/LighterInteractionController.cs`, `Assets/Scripts/LighterGripPoseController.cs`, `Assets/Scripts/LighterController.cs`, `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-21 — 라이터 상호작용 코드 보강

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 한 일: `LighterInteractionController`에 좌우 `GrabLeft`/`GrabRight` InputActionReference 입력 경로를 추가했다. PC 마우스 조작은 커서가 잠긴 Game 뷰에서만 받도록 하고, 앱 포커스를 잃으면 들고 있던 라이터를 놓는다. 라이터를 잡고 있는 동안에도 관 내부 BoxCollider 기준 제한을 LateUpdate에서 적용한다. `LighterGripPoseController`는 같은 프레임의 중복 VirtualGrasp 후처리를 건너뛰고 직전 파지 오프셋을 제거할 수 있도록 해 회전 누적을 막는 방어 처리를 더했다.
- 컴파일 확인: 승인받은 Unity 6000.3.10f1 재컴파일이 오류 없이 끝났다. Console에는 기존 `ControllerHandPoseBridge.cs`의 ActionBasedController 폐기 경고 4건이 있다. PC/VR 실행 동작은 확인하지 않았다. 씬 및 손 프리팹에 액션, 앵커, Renderer, 관 내부 경계를 연결하지 않았다. 잡기 전 손과 라이터 사이의 물리 충돌도 구현하지 않았다.
- 다음 할 일: 프로젝트 소유 손 프리팹과 활성 씬에 입력 액션, 좌우 분리 Renderer, 손가락 관절, Rigidbody/Collider, 실제 관 내부 경계를 연결하는 별도 단계를 진행한다. PC에서 마우스와 손 입력, 잡은 상태 경계 유지, 포커스 상실 해제, 파지 회전 반복 적용을 확인하고 VR 입력은 Quest 3S에서 검증한다.
- 변경 파일: `Assets/Scripts/LighterInteractionController.cs`, `Assets/Scripts/LighterGripPoseController.cs`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-21 — 라이터용 좌우 손 메시 Variant

- 상태: [PC 구조 검증 완료] / [PC 화면·동작 검증 필요] / [VR 검증 필요]
- 한 일: VirtualGrasp SDK 원본과 기준 프리팹을 보존하기 위해 `ReplayBaseLinePhysicalHand_BURIED`를 상속하는 `ReplayBaseLinePhysicalHand_Lighter` Variant를 만들었다. Unity는 한 GameObject에 같은 종류의 `SkinnedMeshRenderer`를 두 개 허용하지 않아 최초 동일 오브젝트 추가 시도는 저장 전에 중단됐다. 구조를 자식 오브젝트 방식으로 조정해 `GleechiHandMesh` 아래에 좌우 Renderer 자식 오브젝트를 두고, 각 분리 메시를 연결했다. 기존 결합 메시 Renderer는 비활성화 상태로 남겼다. 좌우 Renderer의 재질 설정과 49개 본 참조 및 Root Bone이 원본 Renderer와 같은지 저장 후 검사했고 모두 일치했다. 메뉴 도구는 `Assets/Editor/GleechiHandVariantBuilder.cs`에 두었다.
- PC 확인: Unity 6000.3.10f1 재컴파일 성공, 컴파일 실패 없음. 에디터 메뉴 실행 성공 로그가 확인됐고 Console의 최신 Ground Truth는 오류 0, 경고 0이다. Play는 시작하지 않았고 활성 씬은 저장하지 않았다. 원본 결합 Renderer 비활성화, 좌우 메시 GUID, 본 배열 동일성 검증을 통과했다. Prefab YAML을 직접 편집하지 않았다.
- 확인하지 못한 것: 새 Variant를 실제 손 리그에 적용했을 때 좌우 손이 겹치지 않고 올바른 손 포즈를 따르는지 Game View에서 확인하지 않았다. 기존 `MyVirtualGrasp`의 Renderer 참조가 비활성 원본을 가리키는 경우 손 표시가 정상 전환되는지도 실행 검증이 필요하다. Quest 3S 표시와 추적은 확인하지 않았다.
- 다음 할 일: PC Play 검증 단계에서 새 Variant가 참조되는지 확인하고 좌우 손 표시·추적·손 숨김 동작을 확인한다. 결과가 정상이어도 Quest 3S에서 실제 헤드셋 표시와 입력을 검증한다.
- 변경 파일: `Assets/Editor/GleechiHandVariantBuilder.cs` 및 생성 메타 파일, `Assets/Prefabs/ReplayBaseLinePhysicalHand_Lighter.prefab` 및 메타 파일, 이 문서와 `docs/VR_CHECKLIST.md`.
