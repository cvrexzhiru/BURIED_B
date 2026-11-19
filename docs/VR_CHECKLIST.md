# VR 검증 체크리스트

## 단계 2 보완: Quest OpenXR 추적 리그 — [VR 검증 필요]

Standalone OpenXR Loader와 Meta Quest Touch Plus 프로필이 활성화되어 있다. Standalone의 XR Plug-in Management `Initialize XR on Startup`은 켜져 있다. `SampleScene`의 계층은 `XRRig > Camera Offset > ReplayBaseLinePhysicalHand_BURIED`이며, 기존 카메라에는 XRI 기본 입력 액션을 참조하는 `TrackedPoseDriver`가 연결되어 있다. 카메라는 회전 추적만 수행한다. VirtualGrasp가 컨트롤러 포즈를 손목/손 리그로 전달하는지는 Quest에서 직접 확인한다.

### PC 확인

1. Unity에서 `Assets/Scenes/SampleScene.unity`를 열고 컴파일 상태가 완료인지 확인한다.
   - 정상 기준: 컴파일 실패가 없고 Hierarchy에 `XRRig > Camera Offset > ReplayBaseLinePhysicalHand_BURIED`가 보인다.
2. Play를 시작해 SampleScene이 로드되는지 확인한 뒤 Play를 정지한다.
   - 정상 기준: Play 진입/정지가 되며 새 컴파일 오류가 없다. 이 확인만으로 컨트롤러 추적은 검증된 것으로 보지 않는다.

### Quest 3S 확인

1. Quest 3S를 USB Link 또는 Air Link로 PC에 연결하고 Meta Link 앱에서 헤드셋이 연결되어 사용 가능 상태인지 확인한다. Unity Editor의 Play를 시작한다.
   - 정상 기준: 헤드셋에 Meta 홈 화면만 남지 않고 BURIED SampleScene이 표시된다.
2. 고개를 천천히 좌우와 위아래로 움직인다.
   - 정상 기준: 화면 시점이 자연스럽게 회전한다. 플레이어 위치 이동은 추가하지 않았으므로 이동하지 않아야 한다.
3. Unity Editor의 Hierarchy에서 `XRRig > Camera Offset > ReplayBaseLinePhysicalHand_BURIED > GleechiRig > GleechiHandRig`를 펼친다. 각 `Wrist_L`과 `Wrist_R`을 선택해 둔 상태에서 한 번에 한 컨트롤러만 천천히 움직이고 회전한다.
   - 정상 기준: 왼쪽 컨트롤러는 왼손, 오른쪽 컨트롤러는 오른손만 따라간다. Hierarchy에서 해당 손목 Transform이 바뀌고 헤드셋에서 손 메시도 같이 움직인다. 프리팹 루트는 추적 중 고정되어 있어야 하며 손이 순간이동하거나 좌우가 뒤바뀌지 않아야 한다.
4. 같은 동작을 반대쪽 컨트롤러에도 반복하고 Unity Console의 새 오류를 확인한다.
   - 정상 기준: 좌우 대응이 유지되고 Missing Reference, 입력 액션 누락, OpenXR 초기화 오류가 없다.
5. 확인이 끝나면 Unity Editor에서 Play를 정지한다.
   - 정상 기준: Play가 정지하고 씬이 dirty 상태로 남지 않는다. 산소가 약 83초 후 소진되기 전에 확인을 마친다.

실제 Quest 결과를 확인한 뒤에만 이 항목을 [VR 검증 완료]로 바꾼다. 확인 결과(좌/우 추적, 시점 회전, Console)를 개발 로그에 기록한다.

## 단계 2: PC 시뮬레이터 손 입력과 경계

손 위치는 `VG_XRI_Actions`의 PositionLeft/PositionRight 액션에서 처리한다. 현재 `Wrist_L/Wrist_R` 앵커에서 PC 손 시작 오프셋을 잡고 BoxCollider 로컬 좌표로 손목 점을 제한한다. PC Play 캡처에서 양손 메시가 보이며 W는 왼손만, UpArrow는 오른손만 움직였다. 입력 후 손은 Game View상 먼 쪽 끝벽에 매우 가까워 보였다. 렌더러 bounds는 PC Play 중 관 영역으로 임시 확장되고 종료 시 복원된다. Transform 저장값은 실행 중 유지된다. VG primary sensor origin 참조는 null이고 VG 컨트롤러 프로필 Origin 이름은 `XRRig`이며 씬에는 해당 오브젝트가 없다. 손의 시작 포즈가 의도한 위치인지, 메시 전체의 벽 비접촉과 경계, 모든 방향 입력은 아직 확인이 필요하다.

### PC 확인

1. **초기 위치 보존**
   - 확인 방법: `SampleScene`을 PC에서 Play하고 손을 움직이기 전에 Scene 뷰에서 양손 위치를 확인한다.
   - 정상 기준: 양손 메시가 의도한 시작 위치에서 보이고 어느 면에도 닿거나 겹치지 않는다. Transform 저장값만이 아니라 화면상의 손목 위치도 씬에서 조정한 위치와 일치해야 한다.

2. **좌우 키 분리**
   - 확인 방법: W/A/S/D를 각각 눌렀다가 놓고, 이어서 화살표 방향 키를 각각 눌렀다가 놓는다.
   - 정상 기준: W/A/S/D는 왼손만, 화살표 키는 오른손만 움직인다. 기존 PC Play 입력에서 W와 UpArrow의 좌우 분리는 확인했으며 나머지 방향과 동시 입력은 확인이 필요하다.

3. **관 경계**
   - 확인 방법: 각 손을 BoxCollider의 좌우 및 길이 방향 경계까지 계속 움직인다. Inspector의 `Boundary Margin` 값을 바꿔 허용 범위가 달라지는지도 확인한다.
   - 정상 기준: 손목과 손 메시 전체가 BoxCollider 로컬 범위를 넘지 않고 벽에 닿지 않으며, 기본 여유값은 각 면에서 0.05 Unity 단위다.

4. **마우스 시점**
   - 확인 방법: Game 뷰에 포커스를 둔 상태에서 마우스를 위·아래·좌·우로 움직인다.
   - 확인 방법: 마우스를 각 방향으로 충분히 움직여 yaw/pitch 제한까지 시점을 회전한다.
   - 정상 기준: Main Camera 시점만 회전하고 좌우 손 위치·방향은 바뀌지 않으며, 모든 제한 각도에서 관 내부만 보인다.

5. **기존 입력**
   - 확인 방법: XR Device Simulator와 VG_XRI_Actions로 트리거·그립 입력을 확인한다. V 재설정과 Q/E 등 다른 PC 입력도 확인한다.
   - 정상 기준: 기존 컨트롤러 버튼 입력과 다른 PC 키 조작이 유지된다. V는 시뮬레이터 손 오프셋과 카메라 시점을 초기 상태로 되돌린다.

6. **종료 후 상태**
   - 확인 방법: Play를 종료하고 씬 변경 표시와 Git 변경 파일을 확인한다.
   - 정상 기준: Play 중 임시로 바꾼 시뮬레이터 액션 참조와 커서 상태가 복구되고, 저장하지 않은 씬 변경이 남지 않는다.

### Quest 3S 확인 — [VR 검증 필요]

1. Quest 3S에서 왼쪽과 오른쪽 컨트롤러를 각각 움직이고 회전한다.
   - 정상 기준: 각 손이 자기 컨트롤러를 따라간다.
2. 좌우 컨트롤러의 트리거와 그립을 각각 누른다.
   - 정상 기준: 기존 VG_XRI_Actions 컨트롤러 입력이 유지된다.
3. 대여 세션에서 손이 관 내부에서 추적되는지 확인한다.
   - 정상 기준: PC 전용 키보드·마우스 처리로 실제 VR 추적이 달라지지 않는다.

결과를 직접 확인하기 전까지 PC 확인 또는 VR 확인을 완료로 표시하지 않는다.

## 단계 1: 손 교체

진행 전 PC에서 VG_USE_UNITYXRINTERACTION_HAND define이 Standalone에만 추가되었고 Unity 컴파일이 끝났는지 확인한다. VG_XRI_Entries는 Resources의 VG_XRI_Actions를 가리키고, 액션 접두사는 Position, Rotation, Trigger, Grab, Haptics여야 한다. 두 InputActionManager 모두 VG_XRI_Actions를 첫 번째, 기존 XRI Default Input Actions를 두 번째로 둔다. VG_XRI_Entries, Prefab Variant, 씬 연결은 사용자가 에디터에서 구성한 뒤 아래 항목을 확인한다.

1. **양손 추적**
   - 확인 방법: Quest 3S를 착용하고 왼쪽과 오른쪽 컨트롤러를 각각 천천히 움직이고 회전한다.
   - 정상 기준: 해당 손만 대응하는 컨트롤러를 따라가며 좌우가 뒤바뀌거나 함께 움직이지 않는다.

2. **컨트롤러 액션**
   - 확인 방법: 각 컨트롤러의 트리거와 그립을 눌러 본다.
   - 정상 기준: VirtualGrasp가 좌우 입력을 각각 받으며 오류 없이 동작한다.

3. **손 메시 머티리얼**
   - 확인 방법: Prefab Variant의 GleechiRig/GleechiHandMesh를 선택해 Skinned Mesh Renderer의 Materials 참조와 Material의 Shader를 확인한다.
   - 정상 기준: 기존 M_GleechiHands와 SH_GleechiHands 참조가 그대로 유지된다.

4. **기존 컨트롤러 시각 모델**
   - 확인 방법: UniversalController를 비활성화한 상태에서 좌우 손을 움직여 본다.
   - 정상 기준: 에셋 손이 나타나고 기존 컨트롤러 시각 모델은 보이지 않는다. 참조 확인과 사용자 확인 전에는 오브젝트를 삭제하지 않는다.

5. **오류와 중복 장치**
   - 확인 방법: Unity Console을 비우거나 새 세션으로 열고 씬을 실행한 뒤 오류·경고를 확인한다.
   - 정상 기준: Missing Script, Missing Reference, 입력 액션 누락, 중복 Camera/AudioListener 관련 오류가 없다.

6. **범위 보호**
   - 확인 방법: 플레이어 시작 위치와 라이터·불·연료의 변경 여부를 확인한다.
   - 정상 기준: 이번 단계에서 해당 항목은 변경되지 않았다.

결과는 [VR 검증 완료]로 기록하기 전까지 [VR 검증 필요] 상태로 둔다.
