# VR 검증 체크리스트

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
