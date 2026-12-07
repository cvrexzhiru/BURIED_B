# BURIED 에셋 제작·전달 가이드

작성일: 2026-12-07
대상: 에셋을 만들고 적용 테스트를 하는 팀원

## 기본 원칙

- 개발 기준은 이 저장소의 **main** 하나입니다. 게임 코드와 메인 씬(`Assets/Scenes/SampleScene_WorldFramePrototype.unity`)은 main 담당자가 수정합니다.
- 에셋 작업은 **에셋 폴더와 프리팹 안에서만** 합니다. 메인 씬은 열어서 보기만 하고 저장하지 않습니다(씬 충돌 방지).
- Unity 버전은 **6000.3.10f1**만 사용합니다.
- 원격 `dustjddl301` 브랜치는 main에 병합하지 않습니다. 그 브랜치의 에셋 중 필요한 것은 main 담당자가 골라서 옮깁니다.

## 전달 흐름 (Git 사용)

1. GitHub Desktop에서 **main**으로 전환하고 **Fetch/Pull**로 최신 상태를 받습니다.
2. **Branch > New branch**로 `feature/asset-에셋이름` 브랜치를 만듭니다. 예: `feature/asset-hammer`
3. 에셋 파일은 `Assets/_Project/Art/에셋이름/` 아래에만 둡니다.
   - 예: `Assets/_Project/Art/Hammer/SM_Hammer.fbx`, `M_Hammer.mat`, `T_Hammer_BaseColor.png`, `PF_Hammer.prefab`
4. 테스트용 씬은 `Assets/_Project/AssetTest/` 아래에 만듭니다. 빌드 목록(Build Profiles)에는 넣지 않습니다.
5. 커밋할 때 **.meta 파일을 반드시 함께** 커밋합니다. 메시지 형식: `[asset] 망치 모델 추가`
6. Push한 뒤 GitHub에서 PR(`main ← feature/asset-에셋이름`)을 만듭니다. 병합은 main 담당자가 확인 후 합니다.

## 전달 흐름 (Git이 불편할 때)

1. 에셋 폴더(`Assets/_Project/Art/에셋이름/`)를 Project 창에서 우클릭 → **Export Package...**
2. "Include dependencies"는 **끄고**, 해당 폴더만 체크해서 `.unitypackage`로 저장합니다.
3. 파일을 main 담당자에게 전달하면, main 담당자가 브랜치를 만들어 가져옵니다.

## 에셋 기준표

| 항목 | 기준 | 이유 |
|---|---|---|
| 크기 | 1 유닛 = 1m, 실제 크기 | 관 내부가 실제 치수입니다 |
| 피벗 | 잡는 물체: 손잡이 근처 / 고정 물체: 바닥 중앙 | 잡을 때 위치가 자연스럽습니다 |
| 폴리곤 | 소품 약 3,000 이하, 관 본체 약 10,000 이하 | Quest 3S 성능 |
| 텍스처 | **1024×1024 이하**, Base Color + 마스크(Metallic/Smoothness) 정도 | Quest 메모리 (양철통이 좋은 예시) |
| 셰이더 | URP **Lit** 또는 **Simple Lit** | 라이터 조명을 받아야 합니다 |
| Collider | 잡는 물체는 **Box 또는 Convex Mesh Collider 필수** | 잡기 판정이 Collider 표면까지의 거리로 계산됩니다 |
| 부서지는 물체 | 온전한 모델 + **미리 쪼갠 모델**을 따로 준비 | Quest에서는 실시간 파괴 대신 모델을 바꿔 끼웁니다 |
| 이름 | `SM_`(모델), `M_`(머티리얼), `T_`(텍스처), `PF_`(프리팹) | 찾기 쉽습니다 |
| 출처 | 외부 에셋은 `ASSETS.md`에 출처·라이선스 기록 | Asset Store 에셋은 저장소 공개 배포가 금지됩니다 |

## 테스트할 때 꼭 확인할 것

게임은 **라이터 불빛 하나만 있는 어두운 관 안**에서 진행됩니다. 밝은 곳에서 괜찮아도 실제 게임에서는 안 보일 수 있습니다.

1. 주변 조명을 끄고(Lighting > Environment Lighting Intensity 0) 작은 Point Light(Range 약 0.5m, Intensity 약 1.5)를 비춰서 보이는지 확인합니다.
2. 크기는 손(약 18cm)과 관 안쪽 폭(약 50~60cm)에 맞는지 비교합니다.
3. 잡는 물체는 Collider가 모델 모양을 대략 감싸는지 Scene 뷰에서 확인합니다.
4. 단서(도형·숫자)는 약 30~50cm 거리에서 읽히는 크기인지 확인합니다.

## 요청 예정 에셋 (게임 흐름 순서)

| 에셋 | 단계 | 비고 |
|---|---|---|
| 도형·숫자 단서 (관 뚜껑·벽에 그리는 표시) | 5 | 데칼 또는 얇은 면. 어두우면 안 보이고 라이터로 비추면 보이는 정도 |
| 다이얼 자물쇠 | 6 | 자릿수만큼 다이얼, ↑↓ 버튼 위치가 손가락으로 누르기 쉬울 것 |
| 양철통 | 7 | `dustjddl301`의 `Hanging_RectTinCan`을 우선 사용 검토. 뚜껑이 열리도록 몸통·뚜껑 분리 필요 |
| 망치 | 7~8 | 한 손 망치, 길이 약 25~30cm. 머리 부분 Collider 별도 |
| 부서지는 관 뚜껑 | 8 | 온전한 판자 + 금 간 판자 + 부서진 조각 |
