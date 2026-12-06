# 최적화 기준선

작성일: 2026-11-19

## 측정 상태

- Unity: `6000.3.10f1`
- 활성 씬: `Assets/Scenes/SampleScene.unity`
- Play: 정지
- 컴파일: 완료
- Console: 오류 0, 경고 1, 로그 8,078개
- 씬 dirty: Unity가 dirty 상태로 보고함. 기준선 측정에서는 저장하지 않음

## 런타임 구성 기준선

- `SkinnedMeshRenderer`: 1개 (`GleechiHandMesh`)
- `XRDeviceSimulator`: 1개 (`/XR Device Simulator`)
- `ControllerHandPoseBridge`: `InputManager`에 연결됨
- PC 시뮬레이터: `InputManager`에 연결됨
- 산소 최대값: `100`
- 산소 기본 감소율: `1.2 /초`
- 손 위치 배율: `1`
- 손 회전 적용: 켜짐

## 저장소 규모 기준선

| 영역 | 파일 수 | 크기 |
|---|---:|---:|
| `Assets/Samples` | 562 | 약 11.8 MB |
| `Build_Prj` | 205 | 약 170.0 MB |
| `Assets/com.gleechi.unity.virtualgrasp` | 577 | 약 55.7 MB |
| `Assets/Scenes/SampleScene.unity` | 1 | 약 66 KB |

## 확인된 최적화 후보

### 우선순위 1 — 로그와 실행 경로

- `OxygenManager.Update()`가 매 프레임 `Debug.Log`를 호출한다.
- PC 입력 스크립트와 VR 브리지가 같은 씬에 존재한다. 현재 코드상 VR 장치 활성 여부로 일부 분기하지만 손 포즈 갱신 주체가 겹칠 가능성이 있다.
- `ControllerHandPoseBridge`는 컨트롤러를 찾지 못하는 동안 `FindObjectsByType`를 반복할 수 있다.

### 우선순위 2 — Quest 렌더링

- PC 시뮬레이터가 손 `SkinnedMeshRenderer.updateWhenOffscreen`을 임시로 켠다.
- Quest에서는 이 PC 전용 경로가 실행되지 않는지 확인하고, 손 메시 컬링 범위를 별도로 검증해야 한다.

### 우선순위 3 — 프로젝트 규모

- `Build_Prj`는 런타임 프로젝트 참조가 확인되지 않았지만 저장소에서 약 170 MB를 차지한다.
- `Assets/Samples`는 XR Device Simulator와 XRI 입력 액션이 활성 씬에서 참조하므로 전체 삭제할 수 없다.
- VirtualGrasp SDK와 SDK 샘플 원본은 프로젝트 핸드 Variant가 참조하므로 보존한다.

## 변경하지 않은 것

- 코드·씬·프리팹·프로젝트 설정
- 파일 삭제·이동
- SDK 원본과 `Assets/_Recovery`
- Oculus/OpenXR 사용자 변경

## 다음 최적화 단계

1. Oxygen 로그를 개발 전용·주기 로그로 제한
2. PC 시뮬레이터와 VR 포즈 브리지의 실행 경로를 명시적으로 분리
3. 브리지의 컨트롤러 검색을 일회성 초기화로 제한
4. Quest에서 손 렌더러 컬링과 중복 렌더 상태 검증
5. 마지막에 `Build_Prj` 보존 정책과 샘플 에셋 분리 여부 결정

## 1차 최적화 적용 결과

- `OxygenManager`의 매 프레임 로그를 기본 비활성화했다. Inspector의 `enableDebugLogging`을 켜고 `debugLogInterval`을 조정하면 개발 중 주기 로그를 사용할 수 있다.
- `ControllerHandPoseBridge`는 에디터 PC에서 `XRSettings.isDeviceActive`가 false이면 실행하지 않는다. PC 손 포즈는 `PcSimulatorHandControls`, 실제 XR 세션은 브리지가 담당하도록 경로를 분리했다.
- 컴파일 실패 없이 Unity가 ready 상태로 돌아왔고, Play는 시작하지 않았다.
- PC Play에서 `D` 입력으로 왼쪽 컨트롤러가 이동하고 `UpArrow` 입력으로 오른쪽 컨트롤러와 `Wrist_R`가 이동하는 것을 확인했다. 산소 로그는 매 프레임 증가하지 않았다. Quest에서 손 추적과 깜빡임이 개선됐는지는 아직 확인하지 않았다.
