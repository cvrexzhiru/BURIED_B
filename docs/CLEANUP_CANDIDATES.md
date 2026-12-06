# 정리 후보와 참조 확인표

이 문서는 삭제를 승인하는 목록이 아니다. 각 항목은 참조 확인과 사용자 승인을 완료하기 전까지 유지한다.

## 후보 분류

| 항목 | 현재 확인 | 분류 | 다음 확인 |
|---|---|---|---|
| `Assets/Scripts/LighterController.cs` | 활성 `SampleScene` 직접 참조 없음, `_Recovery/0.unity`에서 GUID 참조 확인 | 보류 유지 | 라이터의 최종 손 귀속 방식 확정 후 참조 재검사 |
| `Assets/Scripts/PhysicsHand.cs` | 씬·프리팹·프로젝트 텍스트에서 GUID/타입 참조 없음 | 보류 유지 | VirtualGrasp 대체 여부와 복구 씬 외 참조 재검사 |
| `Assets/Scripts/ControllerHandPoseBridge.cs` | 활성 `SampleScene/InputManager`에 연결됨 | 유지 | VR 손 추적 문제 해결 전 삭제 금지 |
| `Assets/Samples/` | `SampleScene`이 XR Device Simulator 프리팹과 XRI Default Input Actions를 GUID로 참조 | 유지 | Device Simulator를 제거하는 별도 단계 전까지 삭제 금지 |
| `Build_Prj/` | Git 추적 파일 205개, 빌드 산출물. 프로젝트 에셋에서 직접 참조 없음 | 보류 유지 | 저장소 보존 정책 확인 후 별도 승인 |
| `Assets/_Recovery/0 (1).unity`, `0 (2).unity` | 현재 작업 트리에 사용자 추가 파일 | 보존 | 사용자 확인 전 접근·삭제 금지 |
| `Assets/com.gleechi.unity.virtualgrasp/` | SDK 원본 577개 추적 파일 | 보존 | SDK 업데이트·교체 계획 없이는 변경 금지 |
| `VG_Locomotion.cs.meta` | `guid` 없이 Git 충돌 마커만 존재 | 손상 후보 | SDK 원본을 직접 고치지 않고 복구·재임포트 방법 조사 |

## 현재 활성 씬 참조

`SampleScene.unity`에서 현재 확인된 프로젝트 스크립트 참조는 다음과 같다.

- `OxygenManager.cs`: 1개
- `EndHandler.cs`: 1개
- `PcSimulatorHandControls.cs`: 1개
- `ControllerHandPoseBridge.cs`: 1개
- `LighterController.cs`: 0개
- `PhysicsHand.cs`: 0개

추가 GUID 참조 결과:

- `Assets/Samples/XR Interaction Toolkit/3.3.2/XR Device Simulator/XR Device Simulator.prefab`: `SampleScene`에서 참조됨
- `Assets/Samples/XR Interaction Toolkit/3.3.2/Starter Assets/XRI Default Input Actions.inputactions`: `SampleScene`에서 참조됨
- `Assets/com.gleechi.unity.virtualgrasp/Samples/Tests/Resources/Testing/ReplayBaseLinePhysicalHand.prefab`: 프로젝트 소유 핸드 Variant의 원본으로 참조됨
- `Assets/Samples`와 `Build_Prj` 경로 문자열의 직접 참조는 확인하지 못했지만, 위 GUID 참조와 저장소 정책 때문에 지금 삭제하지 않는다.

이 결과는 활성 씬 직접 참조 기준이며, 프리팹·복구 씬·런타임 동적 생성 참조를 포함한 삭제 판정이 아니다.

## 삭제 전 필수 절차

1. 씬·프리팹·스크립트·패키지 참조 검색
2. 후보 비활성화
3. PC Play에서 컴파일·씬 로드·기능 확인
4. 사용자에게 영향 범위 보고
5. 사용자 확인 후 삭제
6. 씬/프리팹 변경과 파일 삭제를 별도 커밋

## 이번 단계에서 하지 않은 것

- 파일 삭제·이동
- SDK 원본 또는 `_Recovery` 수정
- `Build_Prj`와 `Assets/Samples` 정리
- 손 추적 로직 수정
- Oculus/OpenXR 사용자 변경 되돌리기
