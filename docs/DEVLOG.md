# 개발 로그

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
