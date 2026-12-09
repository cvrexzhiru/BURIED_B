# 개발 로그

## 2026-12-09 — 양철통 번호 자물쇠와 망치 넣기 (7·8단계 먼저 연결)

- 상태: PC(XR Device Simulator)와 Meta XR Simulator(VR 경로)에서 처음부터 자물쇠 해제·망치 낙하까지 확인. [실기기 VR 검증 필요] [비밀번호 승인 필요]
- 에셋: 팀원 브랜치 `dustjddl301`의 양철통(Hanging_RectTinCan)을 그대로 가져옴 — `Assets/_Project/Models/HangingRectTinCan/`(FBX·재질·텍스처), `Assets/_Project/Prefabs/Hanging_RectTinCan.prefab`, 열림 동작 `Assets/_Project/Scripts/HangingTinCanController.cs`(GUID 유지). 바닥 뚜껑이 열리고 자물쇠가 떨어지는 구조.
- 배치(메뉴 `BURIED > 개발 씬 > 9. 양철통 자물쇠·망치 넣기 (6단계)`): 관 가운데에서 머리 쪽 0.2m, 왼쪽 위(뚜껑 바로 아래, 왼쪽 벽 2cm 안)에 매달고 자물쇠가 플레이어 쪽을 봄. 전체 0.88배, 몸체 높이 0.6배(관 높이 0.5m에 맞춤) → 약 0.31×0.25×0.32m, 통 아래와 관 바닥 사이 0.24m. 연결 사슬은 뚜껑 너머로 들어가 안에서는 안 보임. 망치(약 0.27m)는 통 안에 눕혀 넣고 처음에는 숨김(`HammerObjective.startAvailable` 끔, 안내는 `OnHammerRevealed`).
- CombinationLockPuzzle(새 스크립트, 양철통 루트)
  - 손(손목·손가락 끝)이 자물쇠 10cm 안이면 안내: VR "X/A 버튼을 눌러 자물쇠를 확인하세요"(가까운 손에 맞춰), PC "B 키를 눌러 자물쇠를 확인하세요".
  - 버튼을 누르면 숫자 3자리 번호판(숫자마다 ▲▼). VR은 자물쇠 앞 8cm에 뜨고 검지 끝으로 누름(판 앞쪽에서 들어올 때만 눌림, 손가락 위치 점 표시, 누를 때 진동), 손을 40cm 넘게 1초 떼면 닫힘. PC는 시선 정면 0.42m에 뜨고 커서가 풀려 마우스로 클릭, B 키로 닫음(닫히면 커서 다시 잠금).
  - 숫자가 비밀번호와 같아지면 "열렸다!" → 0.6초 뒤 번호판 닫힘 → 바닥 뚜껑 Collider 끔 → 자물쇠 떨어짐·걸쇠·뚜껑 열림(팀원 스크립트) → 다 열리면 망치 Reveal()로 떨어짐 → "망치로 관 뚜껑을 쳐서 부수세요".
  - 비밀번호 기본 119(위급할 때 거는 번호). Inspector `Code`에서 바꿈. 6단계 단서(라이터로 비춰 보는 도형·숫자)에서 이 숫자로 이어지게 만들 예정.
- 기존 코드 연결: LighterInteractionController(번호판이 PC 클릭을 쓰는 동안 쥐기 클릭 무시), PcSimulatorHandControls(번호판이 열려 있으면 클릭으로 커서를 다시 잠그지 않음), ControllerHandPoseBridge(자물쇠 근처에서는 시뮬레이터 A/X를 손 내리기에 쓰지 않음).
- 검증: Meta XR Simulator — 손을 자물쇠에 대면 "X 버튼…" 안내, B(A/X)로 번호판, 검지로 1번 ▲·2번 ▲·3번 ▼ 눌러 119 → 열림 → 망치가 관 바닥(관 기준 높이 -0.235)에 떨어지고 자물쇠도 바닥으로 떨어짐. PC — "B 키…" 안내, 번호판 정면 표시, 마우스 클릭 3번으로 119 → 같은 결과. 두 경로 모두 Console 오류 0건.
- 알게 된 점: Meta XR Simulator의 런타임 토글을 끄면 Windows 권한 확인 창("I'm ready")이 뜨며, 승인해야 실제로 꺼진다(취소하면 계속 켜짐). PC 테스트 때는 이 창을 승인해야 한다.

## 2026-12-09 — VR 잡기 판정 시점 수정, 머리 기준점·몸 기준 머리 범위, 시뮬레이터 손 조작

- 상태: Meta XR Simulator(v207.1, Meta Quest 3 프로필)로 VR 경로를 시작 → 라이터·망치 잡기 → 관 파괴 → 탈출까지 확인. [실기기 VR 검증 필요]
- 시뮬레이터 테스트에서 찾은 문제:
  1. VR 그립 잡기 판정이 프레임 앞쪽(입력 처리 단계)에서 이뤄져, VirtualGrasp가 추적 원본 위치로 옮겨 둔 손목으로 거리를 쟀다. 손이 라이터 옆에 있어도 약 2.4m 떨어진 것으로 판정돼 Quest에서도 아무것도 잡을 수 없었을 문제.
  2. 카메라 시작 위치가 관 내부 영역(PlayArea) 뚜껑보다 0.63m 위(관 기준 높이 0.88, 뚜껑 0.25)라 VR 시점이 늘 뚜껑에 눌려 있었다. 고개를 위아래로 움직여도 시점이 따라오지 않았고, 손은 그 높이 기준으로 계산돼 뚜껑에 붙어 보였다.
  3. 걸음을 옮기면 시점이 관 길이(2.2m)를 따라 그대로 미끄러졌다(시뮬레이터 W 1초에 1m).
  4. Meta XR Simulator는 키보드로 헤드셋은 옮기지만 컨트롤러만 따로 옮기는 키가 없다(Input bindings 패널 확인). 컨트롤러는 머리/몸을 따라다니기만 한다.
- 수정:
  - LighterInteractionController: VR 그립 잡기를 LateUpdate(실행 순서 34000, 손 보정 32000 뒤)에서 판정한다. 놓기는 그대로 즉시. 그립이 닿지 않으면 손 표면 간격·손목·물체 위치를 진단 로그로 남긴다. 종료 시 손목이 먼저 사라졌을 때 진단 로그의 NullReference를 막았다.
  - ControllerHandPoseBridge
    - 머리 기준점: 카메라 시작 위치를 관 벽에서 8cm(벽 여유)+6cm(Head Rest Clearance) 안쪽으로 보정해 기준으로 쓴다. 이번 씬은 0.77m 아래(관 기준 높이 0.11)로 옮겨진다.
    - 몸 기준 머리 범위(Limit Head To Body): 기준점에서 좌우 0.15·위아래 0.15·앞뒤 0.2m까지만 움직인다.
    - 손은 화면에 보이는 머리 기준(Hands Follow Head): 실제 머리→실제 손 거리를 그대로 옮기므로 머리가 범위·벽에 막혀도 손이 몸에서 떨어지지 않는다.
    - 시뮬레이터 손 조작(에디터 전용, OpenXR 런타임 이름에 Simulator가 있을 때만): 썸스틱 Y/H/G/J=손 앞뒤·좌우, N(B/Y)=위, B(A/X)=아래, I(썸스틱 누르기)=위로 휘두르기(0.2m, 약 2m/s), B+N 같이=원위치. Quest 빌드에서는 동작하지 않는다.
- 검증(Meta XR Simulator): 그립 거리 2.4m → 0.09m, 라이터 잡기 성공, 망치 잡기 → I로 4회 타격(2.00m/s, 기준 0.80) → 관 뚜껑 파괴 → Escaped "탈출 성공". 머리 범위 안내 로그 확인. 컴파일 오류·Console 오류 0건.
- 주의: Play 중에 스크립트가 다시 컴파일되면(도메인 다시 불러오기) VirtualGrasp 네이티브 플러그인 때문에 다음 Play 종료·시작에서 Unity가 강제 종료됐다(2회: SaveGraspDB, VG_Controller.Initialize). 씬·에셋 손상은 없었다. 스크립트 수정은 Play를 끈 뒤에 하고, Unity Preferences > General > Script Changes While Playing을 "Recompile After Finished Playing"으로 두는 것을 권장한다.
- 확인 필요: PC 시점(관 기준 높이 0.88)과 VR 시점(0.11)의 높이가 다르다. 관 내부 BoxCollider(PlayArea)가 실제 관 모델 내부와 맞는지 씬에서 확인이 필요하다.

## 2026-12-08 — VR 머리·손 보정과 관 안 제한 (ControllerHandPoseBridge)

- 상태: [VR 검증 필요] (PC 동작은 바뀌지 않음, 에디터 PC에서는 이 코드가 실행되지 않음)
- 배경(VR 정밀 분석 결과): ① 처음 헤드셋을 인식한 순간의 방향 전체(위아래·옆 기울기 포함)를 기준으로 삼아, 그 순간 고개가 기울어 있으면 게임 내내 수평이 틀어짐. 재중앙(Meta 버튼 길게)도 반영 안 됨. ② 손도 처음 인식한 순간 기준이라, 그때 컨트롤러가 책상·무릎 위에 있으면 게임 속 손이 계속 엉뚱한 곳(관 밖·벽 속). ③ 머리·손이 관 경계에 막히지 않아 몸을 기울이면 시점이 벽·뚜껑 밖으로 나감.
- 수정:
  - 머리: 좌우 방향만 관의 발 쪽에 맞추고 위아래·옆 기울기는 실제 중력을 그대로 따름. 누워서 천장을 보는 자세면 정수리 방향으로 발 쪽을 판단(누우면 뚜껑을 보고 화면 위쪽이 관 머리 쪽).
  - 손 위치: 실제 머리에 대한 실제 손 위치를 그대로 옮김(몸 기준 1:1). 시작 순간 컨트롤러 위치와 무관.
  - 손 회전: 보정 순간의 컨트롤러 방향을 손 리그 기본 방향으로 맞춤.
  - 다시 맞추기: 시작 트리거로 깨어날 때(Title → WakingUp), 헤드셋 정면 다시 맞춤(XRInputSubsystem.trackingOriginUpdated).
  - 관 안 제한: 시점은 벽·뚜껑·바닥에서 8cm, 손목은 5cm 안쪽으로 제한(관 내부 BoxCollider 기준, PcSimulatorHandControls의 playArea 사용).
  - `PcSimulatorHandControls`에 `PlayArea`·`LeftHandPoseAnchor`·`RightHandPoseAnchor` 읽기 전용 접근자 추가(빌드에서도 사용).
- 검증: 보정 수식을 별도 스크립트로 계산해 확인 — 앉아서 고개 20도 숙임·10도 기울임 상태로 보정해도 나중에 정면을 보면 수평(이전 방식은 위아래 약 20도·옆 약 10도 틀어진 채 유지), 누운 자세에서 뚜껑을 봄, 손 위치가 머리 기준으로 그대로 옮겨짐, 정면 다시 맞춤 뒤 머리·손 일치.
- 조절값(Inspector, XRRig 손 프리팹의 ControllerHandPoseBridge): Head/Hand Wall Margin, Controller To Wrist Offset(손이 실제보다 앞에 보이면 z를 -0.05 정도), Recalibrate On Wake Up / On Recenter.

## 2026-12-08 — 게임 안 문구 한국어로 (한글 폰트 연결)

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 요청: 영문 설명을 한국어로, 간단하게.
- 원인: UiTextSettings에 한글 폰트가 비어 있어 Auto 언어가 영어로 표시됨(Unity 기본 폰트는 Quest에서 한글이 깨질 수 있어 폰트 없이는 영어를 씀).
- 추가: 한글 폰트 나눔고딕 Bold(`Assets/_Project/Fonts/NanumGothic-Bold.ttf`, SIL OFL 1.1, 라이선스 `NanumGothic_OFL.txt` 함께 둠, 출처 google/fonts). 메뉴 `8. 한국어 문구·한글 폰트 설정` — 폰트 연결, 언어 한국어, 문구를 짧게: 시작 "트리거를 당겨 시작", 안내 "망치로 관 뚜껑을 쳐서 부수세요", 탈출 "탈출 성공" / "트리거를 당겨 다시 시작". 영어 문구도 짧게 바꿈(예비용).

## 2026-12-08 — 5c: 망치 머리 방향 반대로, PC 시점 범위 넓힘, 산소 결핍 시야 효과

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 요청(사용자 PC 테스트): ① 수평으로 쥔 망치의 머리와 손잡이 위치를 바꿔 머리(때리는 면)가 눈앞에 오게. ② 고개를 좌우로 더 돌리고, 위로 젖혀 관 머리 쪽 일부가 보이게. ③ 산소는 라이터와 상관없이 계속 줄어드므로, 시간이 지나 산소가 거의 없을 때 시야가 점점 흐려지는 산소 결핍 표현.
- ①: `LighterInteractionController`에 `levelHeadTowardViewer`(기본 켬) 추가 — 수평으로 쥘 때 손잡이→머리 방향을 시선 반대로 두어 머리가 시점 쪽, 손잡이가 앞으로 뻗음. 끄면 예전처럼 머리가 앞쪽 멀리. 고개를 뒤로 젖혀 관 머리 쪽을 보는 중에 쥐어도 방향이 뒤집히지 않도록, 시선이 관 머리 쪽을 향하면 관의 발 쪽을 기준으로 씀. 휘두르기 축은 '손잡이 축 × 때리는 면'이라 그대로 위로 쳐올림.
- ②: `PcSimulatorHandControls` 시점 한계 기본값 좌우 ±45 → ±80도, 위 35 → 115도(뚜껑을 지나 관 머리 쪽까지 젖힘), 아래 35 → 45도. 씬 값은 메뉴 7이 바꿈.
- ③: `OxygenDeprivationEffect` 추가(GameFlow에 붙음). 남은 산소 35%부터 3%까지 점점 심해짐: 흐림(URP Depth of Field Gaussian, 먼 곳부터 → 거의 모든 것), 가장자리 어둡게(Vignette 최대 0.55), 채도 -70, 밝기 -1.2EV. 숨 가쁜 것처럼 주기적으로(4.5초 → 2.2초) 더 흐려졌다 돌아옴. 탈출하면 1.2초에 걸쳐 돌아옴. 실행 중에 Volume·Profile을 만들어 씬 에셋은 늘지 않음. 카메라 Post Processing이 꺼져 있으면(현재 리그는 꺼짐) 효과 시작 때 켜고 끝나면 끔. 그때 씬 Volume의 Bloom·Tonemapping이 새로 보이지 않도록 끔. 에디터 PC 테스트용 F6 = 산소 10% 감소.
- 산소는 현재 씬 값(최대 100, 초당 0.33)으로 약 300초 동안 줄고, 시작 후 약 195초부터 흐려지기 시작.
- 메뉴 `7. 시점 범위·산소 결핍 시야 효과 설정` 추가.
- Quest 주의: 효과가 시작되면 Post Processing(전체 화면 패스)이 켜져 GPU 부담이 늘어남. 프레임이 떨어지면 `useBlur`를 끄고 어두워짐·색 빠짐만 쓰기.

## 2026-12-08 — 5b단계: 망치 쥐는 자세·PC 휘두르기·놓았을 때 떨어져 눕기

- 상태: [PC 검증 완료] / [VR 검증 필요]
- 배경(사용자 PC 테스트): 망치를 쥐고 휘둘러도 '휘두른다'기보다 눕힌 망치를 뚜껑에 갖다 대는 느낌. 망치는 머리가 위로 가게 세워 쥐고, 라이터·망치를 놓으면 관 바닥에 눕혀 보이길 원함.
- 원인: PC 시뮬레이터 손은 키보드로 일정한 속도로 곧게만 움직여 호(arc)와 가속이 없음. 망치는 잡은 순간의 누운 방향 그대로 손을 따라감. 놓을 때 속도·회전을 0으로 만들고 들고 있던 방향 그대로 떨어뜨려, 세워 든 물체는 선 채로 떨어짐.
- 결정(놓기 방식 비교): '놓으면 떨어진 뒤 넘어져 눕기'를 채택. '눕힌 채로 떨어지기'는 손을 떠나는 순간 물체가 공중에서 돌아가 부자연스럽고, 실제 물건은 손을 떠난 방향 그대로 떨어진 뒤 무게 중심 때문에 넘어진다.
- 추가:
  - `HammerSwingPc`(에디터 전용): 망치를 쥔 상태에서 마우스 휠 클릭(또는 F8)으로 손목을 축으로 뒤로 젖힘(0.16초, 55도·4cm 내림) → 빠르게 내리침(0.08초, 반대로 8도·팔 뻗어 16cm 올림) → 0.05초 멈춤 → 0.22초 복귀. 가짜 타격이 아니라 머리가 실제로 뚜껑까지 빠르게 올라가 `HammerStrike` 판정을 그대로 통과(손이 뚜껑에서 너무 멀면 닿지 않음).
  - `DropSettle`(라이터·망치): 놓는 순간 손 속도·회전을 이어받고(상한 2.5m/s·10rad/s) 작은 흔들림을 더함. 떨어진 뒤 0.25초 거의 멈췄는데 긴 축이 위·아래 30도 안이면(선 상태) 물체 윗부분을 옆으로 밀어(0.9m/s) 넘어뜨림(최대 3회, 5초 동안 감시). 처음엔 회전만 줬는데 22.5cm 높이에 바닥이 평평한 라이터가 선 채로 남는 경우가 있어 위쪽을 미는 방식으로 바꿈. 망치 무게 중심은 머리 쪽.
  - 메뉴 `6. 망치 쥐는 자세·휘두르기·떨어짐 설정`: 망치 세워 쥐기(손잡이 축 = 로컬 Y), HammerSwingPc, 라이터·망치 DropSettle, 망치 무게 중심을 씬에 적용.
- 수정: `LighterInteractionController`에 쥔 자세 위에 덧붙이는 회전·이동(`SetHeldPoseOverride`)과, 그동안 관 경계 보정을 직접 하도록 추가. 놓을 때 자동 해제. `HammerStrike`의 F8 가짜 타격 제거(F8은 이제 휘두르기). 메뉴 4번으로 새로 만드는 망치도 세워 쥐기.
- PC 조작: 망치 휘두르기 = 마우스 휠 클릭 또는 F8. 손을 뚜껑 쪽으로 올린 뒤 휘둘러야 닿음. F7(망치 없이 뚜껑 타격)은 그대로.
- PC Play 확인(2026-12-08): 메뉴 6 실행·저장 후 망치를 잡으면 머리가 위로 세워짐, 손을 올리고 휠 클릭으로 휘두르자 실제 타격 인정(3.13m/s, 기준 1.0) → 1/5, 안내 문구 숨김. 라이터를 놓으면 떨어져 누움(기울기 90도), 세워 든 망치를 놓으면 떨어져 넘어져 누움(82도). Console 오류 0.
- 참고: PC 테스트 중 Console 등 다른 창을 클릭하면 Game 뷰 포커스를 잃어 쥔 물체를 놓는다(기존 동작).
- 추가 수정(같은 날, 사용자 PC 피드백): ① 쥔 망치의 때리는 면이 시점 왼쪽을 봐서, 휘두르면 옆으로 치는 것처럼 보임. ② 관 뚜껑 균열이 잘 안 보임.
  - ①: `LighterInteractionController`에 '앞면을 시선 정면으로'(`alignFaceToView`, `faceLocalAxis`) 추가. 쥘 때 손잡이 축을 중심으로 돌려 때리는 면이 시선 정면을 보게 함(시선이 손잡이 축과 거의 나란한 VR은 관의 발 쪽). 때리는 면은 메뉴 6이 모델에서 자동 판단(장도리는 갈고리 쪽이 더 길게 뻗으므로 짧은 쪽이 때리는 면). `HammerSwingPc`는 때리는 면 쪽으로 내리치도록 회전축을 '관 위쪽 × 앞면 방향'으로 바꾸고, 친 뒤 앞으로 12도 넘어가게 함.
  - ②: `BreakableCoffin` 균열을 크게·굵게(줄기 7개, 굵기 1.2cm, 길이 8~20cm에서 칠 때마다 25%씩 길어짐, 줄기마다 잔가지, 맞은 자리 움푹 자국). 첫 타격부터 틈 사이로 빛이 새며 칠수록 밝아지고, 가장 최근 금 근처에 작은 점 조명(그림자 없음)이 생겨 칠수록 밝아짐. 칠 때마다 나뭇조각 3개가 떨어지고 뚜껑 떨림을 2배로. 필드 이름을 바꿔 씬의 예전 값 대신 새 기본값을 씀.
- 추가 수정 2차(같은 날, 사용자 PC 피드백): ① 휘둘러도 관이 잘 안 부서짐(타격이 잘 안 들어감). ② 망치를 세로가 아니라 수평으로 들고 머리(때리는 면)가 위를 향해야 뚜껑을 부순다는 느낌이 더 남.
  - 원인 ①: PC 휘두르기는 팔을 16cm만 뻗어서 손이 낮으면 머리가 뚜껑에 닿지 않음. 판정 영역이 뚜껑 아래 8cm로 좁고, 한 번 친 뒤 머리가 영역 아래로 완전히 내려가야 다음 타격을 받음. 5회가 필요.
  - ①: `HammerSwingPc`에 '뚜껑까지 자동으로 닿기' 추가 — 휘두르기 시작 때 친 자세에서 머리가 뚜껑에 닿는 데 필요한 거리를 계산해 팔을 그만큼 뻗음(+4cm, 최대 45cm, 뚜껑에 막혀 멈춤). `HammerStrike` 판정 영역 12cm, 기준 속도 Soft/Normal/Firm = 0.5/0.8/1.4m/s, 연타 간격 0.25초, 친 높이에서 6cm만 내려와도 다음 타격 준비. 관은 4번에 부서짐.
  - ②: `LighterInteractionController`에 '수평으로 쥐고 앞면을 위로'(`holdLevelFaceUp`) 추가 — 쥘 때 손잡이 축(손잡이→머리)을 시선 앞쪽(관 길이 방향, 누워서 뚜껑을 보면 발 쪽)으로 눕히고 때리는 면을 관 위쪽으로 향하게 함. 켜면 세워 쥐기·앞면 정면 정렬은 쓰지 않음. `HammerSwingPc` 회전축을 '손잡이 축 × 때리는 면'으로 일반화해, 수평으로 쥐면 머리를 아래로 40도 젖혔다가 위로 쳐올리고 20도 더 넘어감(세워 쥘 때는 예전처럼 앞으로 내리침).
  - 메뉴 6을 `6. 망치 쥐는 자세·휘두르기·타격·떨어짐 설정`으로 바꾸고 위 값(수평 쥐기, 휘두르기 각도, 판정 값, 4회)을 씬에 적용. 메뉴 4로 새로 만드는 망치도 수평 쥐기.
- 다음 할 일: Quest에서 수평 쥐기·실제 휘두르기·놓기 확인, 이후 6단계 단서.

## 2026-12-07 — 5단계: 망치 → 관 파괴 → 탈출 사이클 (퍼즐 없이 처음부터 끝까지)

- 상태: [PC 문법 확인] / [PC 컴파일·런타임 확인 필요] / [VR 검증 필요]
- 결정(사용자, 추천값): 퍼즐보다 먼저 망치·관 파괴·탈출을 넣는다. 5회 타격에 부서짐, 타격 감도 Normal(위쪽 1.0m/s), 망치는 관 안 오른손 옆, 안내 문구는 한국어(한글 폰트 연결 전에는 영어), PC 테스트 타격 키 F8(처음 R에서 변경), 망치질로 연료를 추가로 쓰지 않음, 엔딩은 빛 → 흰 화면 → 탈출 문구 → 재시작.
- 망치 에셋: main·로컬·팀원 브랜치(dustjddl301) 어디에도 없어 기본 도형(손잡이 26cm + 머리)으로 임시 망치를 만든다. 팀원 모델이 오면 Hammer의 Handle/Head 겉모양만 바꾸면 된다.
- 추가:
  - `HammerStrike`: 쥔 망치 머리가 관 천장 아래 8cm 타격 영역에 들어오는 순간의 위쪽 속도로 판정(쥔 물체는 충돌을 끄므로 충돌 이벤트를 쓰지 않음). Soft/Normal/Firm 프리셋, 0.3초 쿨다운, 영역을 벗어나야 다음 타격, 타격 시 쥔 손 진동. 에디터 전용 F8 키 테스트 타격.
  - `BreakableCoffin`: 타격 횟수, 맞은 자리에 금(4번째부터 금 사이로 빛), 뚜껑 떨림, 5회째 뚜껑 숨김 + 관 상자 맨 위 면 제거(하늘이 보임) + 판자 조각 + 빛 → 0.8초 뒤 `GameFlowManager.TriggerEscape()`.
  - `HammerObjective`: 망치 등장(`startAvailable`, 나중에 `Reveal()`)과 안내 문구 시점(`OnPlayingStart` / `OnHammerRevealed` / `OnHammerGrabbed` / `Never`). 지금은 플레이 시작 1.5초 뒤 문구, 처음 칠 때 숨김.
  - `HintPresenter`(시야 아래쪽 안내 문구, 이후 단서·자물쇠에도 사용), `UiTextSettings`(언어·한글 폰트 한 곳에서 관리), `WorldTextPanel`(시작·안내·엔딩 공용 World Space 문구 판).
- 수정:
  - `LighterInteractionController`: 여러 물체에 붙일 수 있게 일반화. 한 손에 하나만 쥠, 같은 입력 한 번에 놓기+다른 물체 잡기 방지, 손이 두 물체에 닿으면 가까운 쪽 우선. `Grabbed` 이벤트, `logDiagnostics`(망치는 끔). 라이터 동작과 필드 이름은 그대로.
  - `GameFlowManager`: 탈출 엔딩(연료 정지 → 흰 빛 → 밝은 배경에 탈출 문구 → 4초 뒤 다시 시작 안내, 시작 입력으로 재시작). 시작 문구도 한국어/영어 선택. 문구 판 생성은 `WorldTextPanel`로 옮김.
  - `ScreenFader`: 눈꺼풀과 별개인 전체 화면 색 덮개(`SetFlash`/`FadeFlash`), 세상 숨기기 배경색 지정.
  - `OxygenManager`: `StopDepletion()`.
  - `BuriedDevSceneSetup`: 메뉴 `4. 망치·관 파괴·탈출 오브젝트 추가`, 점검 메뉴에 망치·관 파괴·폰트 항목. 망치에도 같은 잡기 컴포넌트가 생기므로 메뉴 1~3은 LighterController가 있는 쪽을 라이터로 찾도록 수정.
- PC 조작 추가: 망치는 라이터와 같이 좌/우 클릭으로 잡기·놓기, F8 = 테스트 타격(망치를 쥔 상태), F7 = 망치 없이 뚜껑 테스트 타격, F = 쥔 물체 모두 놓기.
- 확인하지 못한 것: Unity 컴파일·메뉴 실행·Play, 관 상자 위쪽 면 제거가 실제로 하늘을 보여 주는지, Quest 실기기 타격 감도·진동·문구 가독성. 효과음은 에셋이 없어 비어 있음(BreakableCoffin에 AudioSource와 클립을 연결하면 재생).
- 에디터 작업: `BURIED > 개발 씬 > 4. 망치·관 파괴·탈출 오브젝트 추가` → Scene 뷰에서 망치 위치 확인 → Ctrl+S → `2. 점검`.
- 다음 할 일: PC Play로 F8(또는 F7) 5회 → 탈출 → 재시작 확인 후 커밋. 한글 폰트(Noto Sans KR) 연결. 이후 6단계 단서.
- 추가(같은 날): 망치 모델 교체. OpenGameArt "Hammer"(Kutejnikov, CC0, 약 27cm 장도리)를 사용. 쓰는 파일은 FBX와 BaseColor·Normal_OpenGL·AO·Metallic·Glossiness. 텍스처는 1024로 줄이고(약 22MB → 3.5MB, 노멀은 다시 정규화) Metallic(RGB)+Glossiness(A)를 URP용 `T_Hammer_MetallicSmoothness.png`로 합침. 에디터 메뉴 `5. 망치 모델 적용`이 폴더를 `Assets/_Project/Art/Hammer`로 옮기고, 불러오기 설정(축 변환·애니메이션·재질 가져오기 끔·최대 1024)과 `M_Hammer`(URP Lit)를 만든 뒤, Hammer 아래에 모델을 넣어 머리를 Head 위치에 맞추고 Handle/Head 상자 Collider를 모델 크기에 맞춘다(임시 도형은 겉모양만 끔). `HammerObjective`는 처음 꺼져 있던 Renderer·Collider를 다시 켜지 않도록 수정.
- PC 확인 중 발견·수정(같은 날): 안내 문구가 1.2m 앞에 있어 관 뚜껑(VR)·바닥(PC 시점)에 가려 보이지 않았다. `WorldTextPanel`에 '항상 맨 앞에 그리기'(UI 재질 깊이 검사 끔)를 추가하고 안내 문구를 0.6m·아래 0.14m·글자 26px로 옮김(필드 이름을 바꿔 새 기본값 적용). 메뉴 5번 첫 실행 때 FBX 루트의 x100 배율을 1로 덮어써 모델이 0.3cm가 되던 문제를 고치고(루트 배율 유지 + 크기 이상 시 27cm로 보정), 손잡이 Collider 굵기를 아래쪽 절반에서 재도록 수정. 에디터 전용 테스트 키를 F8(망치를 쥔 상태 타격)·F7(망치 없이 뚜껑 타격)로 둠. 처음 고른 R·T는 XR Device Simulator가 쓰는 키라(T=Toggle Manipulate Left, R=Toggle Mouse Transformation Mode) 시뮬레이터 UI에서 NullReferenceException이 났다. PC Play 확인: 시작 → 눈 뜨기 → 안내 문구 표시 → 첫 타격에 문구 숨김 → 5회째 파괴(빛) → 흰 화면 → ESCAPED → 4초 뒤 다시 시작 안내 → Enter로 시작 화면 복귀까지 정상.

## 2026-12-07 — 4단계: 게임 흐름 (시작 화면 → 눈 뜨기 → 플레이)

- 상태: [PC 문법 확인] / [PC 컴파일·런타임 확인 필요] / [VR 검증 필요]
- 결정: 시작은 트리거(VR)/Enter(PC), 눈 뜨기는 눈꺼풀+밝기 약 7초(+시작 전 0.8초 암전), 깨어나는 동안 고개·손 이동 허용·라이터만 잠금, 연료는 눈 뜨기 후 감소.
- 추가: `GameFlowManager`(상태 Title/WakingUp/Playing/Failed/Escaped, StateChanged 이벤트, TriggerEscape), `ScreenFader`(실행 중 Screen Space - Camera 캔버스·검은 판·그라데이션 눈꺼풀 생성, 근거리 클립면 바로 앞 유지, 시작 화면용 세상 숨기기), `EyeOpeningEffect`(Inspector 곡선).
- 시작 문구: 실행 중 World Space 캔버스를 눈앞 1.5m에 만들어 시선을 따라오게 함. 시작 화면 동안 카메라는 UI 레이어만 그려 관에 가리지 않게 함. 기본 문구는 Quest 글꼴 호환을 위해 영어(Inspector에서 변경 가능).
- 수정: `OxygenManager` 시작 옵션(`depleteOnStart`, 기본 켜짐=기존 동작)과 `StartDepletion()`. `LighterInteractionController.GrabLocked`(잠금 중 새로 잡기만 막음). `VG_XRI_Actions`에 `StartGame`(Enter, 숫자패드 Enter, 좌우 triggerPressed).
- 편의: 에디터 전용 `devSkipIntroInEditor`(인트로 건너뛰기), 실패 후 4초 뒤 시작 입력으로 씬 다시 시작.
- 변경하지 않은 것: `EndHandler`(검증된 암전 그대로), 손·라이터 파지 로직, PC 시뮬레이터.
- 에디터 작업: `BURIED > 개발 씬 > 3. 게임 흐름 오브젝트 추가` → Ctrl+S → `2. 점검`.

## 2026-12-07 — 기획 확정, VR 잡기 토글, Quest 빌드 설정 메뉴, 팀 운영 규칙

- 상태: [PC 문법 확인] / [PC 컴파일 확인 필요] / [VR 검증 필요]
- 결정(사용자): 도구는 망치. 흐름은 단서(도형·숫자 관계) → 양철통 다이얼 자물쇠 → 망치 낙하 → 망치로 관 파괴 → 탈출. 본인 저장소 main이 개발 기준, 팀원은 에셋 제작·테스트 담당. 조작·설정은 추천안(사용하기 쉬운 방향).
- 변경 (코드):
  - `LighterInteractionController`: VR 잡기 기본값을 토글(그립 한 번=잡기, 다시=놓기)로 변경. Inspector `Vr Grab Mode`에서 Hold(누르는 동안만)로 되돌릴 수 있음. 눌림/뗌 기준 0.5/0.2 유지.
  - `Assets/Editor/BuriedQuestSetup.cs` 추가: `BURIED > Quest 빌드 설정` 메뉴. Android Meta Quest Support·컨트롤러 프로필, PC(Link) Oculus Touch·Touch Plus 프로필, XR Device Simulator EditorOnly 태그, 패키지 `com.mokwon.buried`·회사명 `Mokwon`·최소 API 29, Quest 화질 시작값(MSAA 4x, HDR 끔, 렌더 스케일 1.0)을 Unity API로 적용. 읽기 전용 점검 메뉴 포함.
- 변경 (문서·저장소): AGENTS.md에 확정 흐름·조작 기본값·팀/브랜치 운영·Unity 버전·OpenXR 설정 커밋 예외 추가. docs/ASSET_PIPELINE.md(팀원 에셋 전달 가이드) 추가. `.gitignore`에 `Assets/_Recovery/` 추가(기존 추적 파일은 그대로).
- 확인하지 못한 것: Unity 컴파일과 메뉴 실행 결과(이 기록 직후 진행), Quest 실기기.
- 다음 할 일: 메뉴 실행 → 점검 → 씬 저장 → 커밋. 이후 4단계(시작 화면·눈 뜨기).

## 2026-12-07 — Prototype 씬 개발 기준화와 VR 입력·표시 보정

- 상태: [PC 문법 확인] / [PC 컴파일 확인 필요] / [PC 검증 필요] / [VR 검증 필요]
- 배경: 빌드 목록의 `SampleScene`에는 라이터 스크립트가 없고, `SampleScene_WorldFramePrototype`의 VR 잡기 입력이 비어 있으며 점화는 Space에만 연결돼 있었다. FadeCanvas는 카메라 없는 Screen Space - Camera라 VR에 보이지 않을 가능성이 있고, 손 프리팹 카메라 근거리 클립면 0.3m 때문에 VR에서 관 뚜껑·벽·손이 잘릴 수 있었다.
- 변경 (코드):
  - `EndHandler`: UTF-8로 다시 저장. 실행 시 FadeCanvas를 MainCamera에 연결하고 평면을 근거리 클립면 바로 앞에 둔다. 중복 호출 방지, FadeCanvas 누락 경고, 암전 완료 후 월드 숨김(옵션) 추가. 공개 필드 `fadeCanvas`, `fadeDuration`과 `TriggerEnd()` 연결은 유지.
  - `LighterController`: VR 컨트롤러 점화 입력은 라이터를 든 손일 때만 반응. XR Device Simulator 가상 트리거는 무시하고 PC는 Space 유지.
  - `LighterInteractionController`: 잡은 손 확인용 `IsHeldByLeftHand`/`IsHeldByRightHand` 추가. VR 그립 잡기·놓기 기준값(0.5/0.2)을 Inspector에 노출해 그립을 완전히 펴지 않아도 놓이게 함.
  - `ControllerHandPoseBridge`: VR 세션 동안 카메라 근거리 클립면을 0.03m로 낮추고 종료 시 복원(Inspector 노출).
  - `VG_XRI_Actions.inputactions`: `ToggleLighter`에 `<XRController>{LeftHand}/triggerPressed`, `<XRController>{RightHand}/triggerPressed` 추가.
  - `Assets/Editor/BuriedDevSceneSetup.cs` 추가: `BURIED > 개발 씬` 메뉴. 빌드 목록을 Prototype 씬 우선으로 바꾸고(SampleScene은 목록 유지·비활성), 라이터 VR 잡기 입력과 좌우 손 숨김 메시를 Unity API로 연결한다. 씬은 저장하지 않는다. 읽기 전용 점검 메뉴 포함.
- 변경하지 않은 것: 씬·프리팹 YAML, PC 시뮬레이터 손 로직, 연료 수치, VirtualGrasp SDK(`VG_Locomotion.cs.meta` 손상 포함), OpenXR 설정 파일.
- 확인하지 못한 것: Unity 컴파일(이 환경에서는 문법 검사만 함), PC Play, Quest 3S 동작.
- 내가 에디터에서 할 일: 컴파일 오류 확인 → `BURIED > 개발 씬 > 1` 실행 → 결과 확인 후 Ctrl+S → `2. 개발 환경 점검`으로 확인 → PC Play 회귀 확인.
- 보완(같은 날): `개발 환경 점검`에서 FadeCanvas가 ScreenSpaceOverlay로 보고됨을 확인했다. 카메라가 빈 Screen Space - Camera 캔버스를 Unity가 Overlay로 보고하므로, `EndHandler`는 World Space가 아니면 Camera 모드로 바꾼 뒤 MainCamera에 연결하도록 수정했다. 점검 메뉴 판정도 같이 고쳤다. [PC 컴파일 확인 필요]
- 다음 할 일: Quest 대여 시 VR_CHECKLIST의 2026-12-07 항목 수행. 근거리 클립면 보정이 12/3의 "관 밖 시점" 증상과 관련 있는지 확인한다.

## 2026-12-03 — Quest 헤드셋과 좌우 컨트롤러 포즈 연결

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 관찰: 사용자 재현 두 건에서 XR 디스플레이 시작과 PC 시뮬레이터 종료가 기록됐지만 관 밖 시점과 추적 증상이 계속됐다.
- 변경: `ControllerHandPoseBridge`가 Unity XR에서 헤드셋과 양쪽 컨트롤러의 포즈를 읽는다. 첫 헤드셋 포즈를 씬의 카메라 시작 위치에 맞추고 이후 위치와 회전 변화량을 반영한다. 좌우 손은 각 컨트롤러의 변화량을 기존 시작 자세에 적용한다. 장치별 최초 유효 포즈를 Console에 기록한다.
- 다음 할 일: Quest Link에서 최초 포즈 로그와 관 내부 시점, 고개·양손 움직임을 확인한다. PC 조작은 헤드셋을 분리한 새 Play에서 확인한다.

## 2026-12-03 — Quest Link에서 PC 시뮬레이터 전환 수정

- 상태: [PC 컴파일 확인] / [PC 검증 필요] / [VR 검증 필요]
- 관찰: Quest Link의 OpenXR 세션이 `FOCUSED`인 실행에서도 마우스가 시점을 움직였고, 헤드셋과 컨트롤러 이동에 따른 화면 변화는 확인되지 않았다.
- 변경: `PcSimulatorHandControls`는 실행 중인 XR 디스플레이를 기준으로 VR로 전환한다. 전환 시 PC 카메라와 손 보정을 복원하고 XR Device Simulator를 종료한다.
- 다음 할 일: Link에 진입한 뒤 전환 로그, 고개와 양손 추적, 관 내부 시작 시점을 확인한다. 헤드셋을 연결하지 않은 새 Play에서 PC 조작을 재검증한다.

## 2026-11-26 — PC 손 시작 위치 및 연료 표시 조정

- 상태: [PC 설정 확인 완료] / [PC 런타임 검증 필요] / [VR 검증 필요]
- 한 일: 양손 시작 좌표의 Z를 `0.12`에서 `-0.22`로 바꿔 머리 쪽으로 34cm 옮겼다. PC의 `V` 초기화를 제거하고 시뮬레이터의 `V` 바인딩은 PC Play 동안 비활성화했다. 기준 씬의 `Box > Canvas`를 꺼서 연료 게이지를 화면에서 숨겼다.
- 확인한 것: Unity 재컴파일 오류 0건, 시작 좌표 저장, 게이지 Canvas 비활성, 별도 FadeCanvas와 기존 고갈 이벤트 및 연료 소모율 유지.
- 다음 할 일: PC에서 양손 위치, `V` 무반응과 파지·점화, 게이지 없는 상태에서 불꽃 감쇠와 고갈 암전을 확인한다. Quest는 별도로 확인한다.

## 2026-11-26 — PC 양손의 관 내부 시작 자세

- 상태: [PC 설정 확인 완료] / [PC 런타임 검증 필요] / [VR 검증 필요]
- 한 일: 기준 씬의 PC 시뮬레이터에 좌우 팔 계층과 관 기준 손목 목표 `(-0.17, -0.16, 0.12)`, `(0.17, -0.16, 0.12)`를 연결했다. 양팔을 함께 옮겨 시작 자세를 잡고, 기존 경계 보정과 V 초기화에서 이 위치를 사용한다.
- 확인한 것: Unity 재컴파일 오류 0건이며 기준 씬의 옵션, 팔 참조, 좌표가 저장되었다.
- 다음 할 일: PC 실행 직후 양손의 화면상 시작 위치, V 복귀, 양손 라이터 파지를 다시 확인한다. 실제 Quest 시작 자세는 별도로 검증한다.

## 2026-11-26 — 근거리 불꽃 표시 교체

- 상태: [PC 설정 확인 완료] / [PC 런타임 검증 필요] / [VR 검증 필요]
- 한 일: 기준 씬 점화구에 충돌체 없는 표시 면 하나와 프로젝트 소유 불꽃 셰이더·재질을 연결했다. 새 불꽃은 밑부분을 기준으로 크기가 줄어들며, 새 렌더러가 연결된 상태에서는 기존 파티클을 재생하지 않는다. 기존 파티클은 비교용으로 보존했다.
- 확인한 것: 스크립트 재컴파일 오류 0건, 셰이더 임포트, 재질과 렌더러 및 불꽃 기준점의 씬 참조, 기존 연료율과 암전 연결을 확인했다.
- 다음 할 일: Game 탭에서 근거리 불꽃, 연료 감쇠 및 소화를 확인한 뒤 관 끝 모서리 조정을 진행한다.

## 2026-11-26 — 기준 씬 연료 소모 시간 조정

- 상태: [PC 설정 확인 완료] / [PC 런타임 검증 필요] / [VR 검증 필요]
- 한 일: `SampleScene_WorldFramePrototype`에서 기본 소모율과 점화 중 추가 소모율을 각각 초당 `0.33333334`로 저장했다. 최대 연료 100, 기존 게이지와 `EndHandler.TriggerEnd()`의 3초 암전 연결을 유지했다.
- 확인한 것: Unity에서 두 Inspector 값을 다시 읽고, 씬에 저장된 값과 고갈 이벤트를 확인했다.
- 확인하지 못한 것: 첫 암전까지의 실제 PC·Quest 시간은 측정하지 않았다.
- 다음 할 일: 계속 소화와 연료가 가득 찬 상태에서부터 계속 점화하는 경우를 두 세션으로 재고, 불꽃 모양 교체를 별도 단계로 진행한다.

## 2026-11-22 — 라이터 점화부 방향과 해제 위치 안정화

- 상태: [Inspector 수정 반영] / [PC 런타임 검증 대기] / [VR 검증 필요]
- 한 일: 테스트 씬 `SampleScene_WorldFramePrototype`에서 `Lighter_FBX` 루트 회전 X를 90°에서 0°로 바꾸고, 좌우 `Lighter Local Euler Angles`의 X도 0°로 맞췄다. `ReleaseLighter`는 손에서 분리하기 직전 월드 위치·회전을 보관하고, 부모 분리 후 Transform과 Rigidbody에 같은 포즈를 지정한 다음 원래 중력·충돌 설정을 복원하도록 보강했다. 씬은 아직 저장하지 않았다.
- 확인한 것: FBX 점화부 관련 하위 파트 `Flint Wheel`과 `Fuel Lever`가 모델 로컬 +Y 쪽에 있다. Inspector에서 루트 X=0° 및 양손 파지 X=0° 적용을 확인했다. 코드 diff 공백 검사는 통과했다.
- 확인하지 못한 것: 양손 파지 시 점화부가 실제 Game 뷰에서 위를 향하는지, 놓은 프레임에 라이터가 같은 위치에 남은 채 아래로 떨어지는지 확인 전이다. Unity 재컴파일과 PC 런타임 검증, Quest 3S 검증이 남아 있다.
- 다음 할 일: 승인된 Unity Play 세션에서 좌우 손을 각각 시험하고, 놓기 직후 위치가 튀거나 사라지지 않으며 중력으로 내려가는지 확인한다. 정상 결과 후 테스트 씬만 저장하고, 실패하면 Console/Transform을 기록해 경계 제한과 충돌을 별도 진단한다.
- 변경 파일: `Assets/Scripts/LighterInteractionController.cs`, `Assets/Scenes/SampleScene_WorldFramePrototype.unity`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-22 — 라이터 획득 판정과 PC 손 경계 조정

- 상태: [코드·씬 설정 반영] / [PC 런타임 검증 필요] / [VR 검증 필요]
- 한 일: `LighterInteractionController`의 획득 기준을 손목 중심 거리에서 손바닥·손가락 본 구간과 라이터 활성 Collider 사이의 최소 표면 간격으로 변경했다. 손바닥·손가락 반경을 Inspector에 노출하고, PC 클릭 때만 클릭 입력, 커서 잠금 여부, 표면 간격, 획득/범위 밖 판정을 로그로 남긴다. 테스트 씬에서 `grabDistance=0.05m`, `boundaryMargin=0.02m`, `handBoundaryClearance=0.01m`, `forearmBoundaryRadius=0.03m`를 설정했다. 손 충돌 반경, 관 물리 Collider, 원본 씬·프리팹은 변경하지 않았다.
- 확인한 것: Unity Inspector에서 승인된 네 값을 적용하고 `SampleScene_WorldFramePrototype`만 저장했다. 씬 diff에는 해당 값과 새 Inspector 반경 기본값만 반영됐다. 작업 트리에는 이 씬과 상호작용 스크립트 외에 기준선에 이미 있던 미추적 파일이 그대로 남아 있다.
- 확인하지 못한 것: 현재 Unity CLI가 실행 중 Editor에 연결되지 않아 컴파일 상태와 Console을 CLI로 확인하지 못했다. Play 실행 및 실제 좌우 마우스 입력을 하지 않아 표면 간격 판정, 손 접근 거리, 라이터 파지·낙하·떨림은 PC 런타임 검증 전이다. VR 입력 액션 참조는 비어 있어 Quest 동작은 확인하지 않았다.
- 다음 할 일: Unity가 변경 스크립트를 컴파일했는지 Console을 읽고, 승인 후 Play 테스트에서 왼손 왼쪽 클릭과 오른손 오른쪽 클릭, 손 이동 한계, 라이터 해제와 경계 유지 여부를 각각 확인한다. 클릭 로그의 표면 간격이 `0.05m` 이내인지 진단한다. 입력액션 연결과 Quest 파지는 VR 세션에서 검증한다.
- 변경 파일: `Assets/Scripts/LighterInteractionController.cs`, `Assets/Scenes/SampleScene_WorldFramePrototype.unity`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-22 — 라이터 파지 위치 누적 보정 수정

- 상태: [PC 파지 안정성 확인] / [파지 자세 보정 필요] / [VR 검증 필요]
- 한 일: PC 테스트에서 라이터가 손을 따라 이동하며 떨리고, 두 개처럼 보이고, 눕는 문제가 보고됐다. 코드에서 잡은 상태에도 `LateUpdate`마다 관 내부 보정을 적용하며 현재 위치에 보정량을 더하고 있었고, 좌우 파지 회전 설정은 모두 0도였다. `LateUpdate`에서 손 앵커 기준 파지 Transform을 매번 다시 지정한 뒤 관 경계를 제한하도록 변경해 이전 프레임 보정이 누적되지 않게 했다. 물리 경계와 손 숨김/라이터 표시 흐름은 유지했다.
- 확인한 것: 저장 씬 계층에는 `Lighter_FBX` 루트 하나가 있고, FBX 모델은 `Flint Wheel`, `Fuel Adjuster`, `Fuel Lever`, `Lighter` 하위 파트로 구성된다. 사용자 PC Play 결과 수정 후 떨림·위치 누적과 두 개처럼 보이는 현상이 없어졌고, 손 선택에 따른 숨김도 동작했다. 눕는 파지 자세는 남아 있다. 재컴파일 결과 새 컴파일 오류는 없고 기존 `ControllerHandPoseBridge` 폐기 경고 4건만 남았다.
- 확인하지 못한 것: 자연스러운 파지 회전·위치 오프셋은 아직 조정하지 않았다. 같은 Play 세션 Console에 `XRDeviceSimulatorUI.PushCurrentButtonState`의 NullReferenceException과 `Manipulate Right/Keyboard/space` 입력 예외가 표시됐지만 라이터 파지 코드와의 관련성은 확인하지 않았다.
- 다음 할 일: Edit 모드에서 손목 기준 방향과 모델 축을 확인하고 테스트 씬의 좌우 `lighterLocalPosition`/`lighterLocalEulerAngles`를 조정한다. 승인된 Play 세션에서 양손 각각의 파지 방향과 손가락 정렬을 검증한 뒤 테스트 씬만 저장한다. 시뮬레이터 예외는 별도 진단이 필요하면 분리해 다룬다. VR은 별도 세션에서 검증한다.
- 변경 파일: `Assets/Scripts/LighterInteractionController.cs`, 이 문서와 `docs/VR_CHECKLIST.md`; 손별 파지 오프셋을 바꾸면 `Assets/Scenes/SampleScene_WorldFramePrototype.unity`도 포함한다.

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

## 2026-11-22 — 라이터 파지 방향 및 손 경계 연동

- 상태: [PC 검증 대기] / [VR 검증 필요]
- 한 일: `LighterInteractionController`가 파지 중 라이터를 손목에 다시 맞춘 뒤 별도로 관 안쪽으로 밀던 처리를 PC 시뮬레이터 손 경계에 연결했다. PC 손 경계는 파지한 라이터 Collider 경계까지 포함해 손목과 라이터를 함께 제한하며, 놓으면 추가 물체 경계를 해제해 Rigidbody 낙하 처리를 이어간다. 테스트 씬의 라이터 기본 자세는 루트 X=90°로 유지하고 양손 파지 오프셋은 X=0°로 맞춰 점화부 상향 자세를 시험하도록 했다.
- 코드/정적 확인: `git diff --check` 통과. Unity Play 시작 후 Console에서 새 컴파일 오류는 확인되지 않았고 기존 VirtualGrasp/Unity 로그만 보였다.
- PC 확인: 첫 Play 테스트에서 우클릭 파지는 성공했지만 사용자는 놓은 뒤 라이터가 시점 바로 아래로 이동해 떨어지고, X 회전이 90°에서 0°로 바뀌지 않는 것으로 보인다고 보고했다. Console의 해제 월드 위치는 `(0.065, -0.112, -0.557)`이었다. 씬에 직렬화된 양손 파지 오프셋은 X=0°이고 대기 루트 자세는 X=90°다. 이 값들은 서로 다른 좌표 기준이므로 실제 파지 중 로컬 회전을 추가 확인해야 한다.
- 후속 보강: 라이터 루트 원점 대신 활성 Collider의 월드 중심을 손목 기준점에 맞추도록 `LighterInteractionController`를 수정했다. 파지 때 손목 위치, Collider 중심, 로컬/월드 회전과 설정 오프셋을 한 번 출력하고 해제 때 손목과 라이터 위치 차이를 출력하는 제한 로그를 추가했다. 이 로그는 원인 확인 뒤 제거한다.
- PC 진단: 수정 코드의 Unity 재컴파일은 오류 0건으로 끝났고 기존 `ActionBasedController` 폐기 경고 4건이 남았다. Play에서 실제 파지 로그는 설정/로컬 회전 X=0°였으나, Collider 중심이 손목 기준과 어긋났다. 해제 로그의 라이터 위치는 `(−263.551, 183.707, −863.774)`, 손목은 `(−0.330, 0.230, −1.080)`으로 크게 벌어졌고, 직후 관 경계 보정도 큰 값을 기록했다. 이는 Transform 변경 직후 `Collider.bounds.center`가 오래된 값일 수 있는데 해당 값을 반복 보정에 사용한 문제와 일치한다. 사용자가 말한 X=90°는 대기 루트 자세일 수 있으며, 실행 중 진단 로그의 설정·로컬 각도는 0°였다.
- 후속 보강: 파지 중심 계산과 진단 출력에서 `BoxCollider.center`를 Transform으로 직접 월드 변환하도록 바꿨다. 지원되는 다른 Collider도 각자의 로컬 중심을 직접 변환하고, 지원하지 않는 유형은 지연될 수 있는 `bounds` 대신 루트 위치를 사용한다.
- PC 확인 상태: 중심 계산 수정본 재컴파일은 오류 0건으로 완료했다. 사용자는 자세와 해제 위치 문제가 남았다고 보고했으며 PC 동작 검증은 미완료다. `git diff --check`는 통과했다.
- 확인하지 못한 것: Quest 3S에서 파지 방향, 손목·라이터 동시 경계, 해제 후 물리 낙하를 확인하지 않았다. [VR 검증 필요]
- 다음 할 일: 양손 각각 파지 자세를 점검하고, 해제 전후 Collider 중심/Rigidbody 위치를 같은 기준으로 비교해 원인을 확인한다. 로그는 원인 확인 전까지 진단에 사용한다. 테스트 씬 저장은 별도 승인 전까지 하지 않는다.
- 변경 파일: `Assets/Scripts/LighterInteractionController.cs`, `Assets/Scripts/PcSimulatorHandControls.cs`, `Assets/Scenes/SampleScene_WorldFramePrototype.unity`(Inspector의 양손 파지 X 값은 저장 전), 이 문서와 `docs/VR_CHECKLIST.md`.

- 후속 PC 재검증: 최신 Collider 중심 계산 수정본을 Unity 6000.3.10f1에서 재컴파일했고 오류 0건, 기존 `ActionBasedController` 폐기 경고 4건을 확인했다. Unity Play에서 사용자는 라이터 자세와 해제 위치 문제가 모두 남았다고 보고했다. Play는 승인 후 정지했고 씬은 저장하지 않았다.
- 진단 해석: 파지 시 BoxCollider 중심과 손목 월드 위치가 일치했고, 파지 로컬 위치는 거의 0이었다. 따라서 이전에 관측한 큰 누적 이탈 원인은 이번 로그에서 재현되지 않았다. 다만 해제 로그는 라이터 루트 원점 `(−0.007, −0.083, −0.715)`과 손목 `(−0.015, −0.112, −0.606)`을 비교해 약 11cm 차이를 출력한다. Collider 중심을 손목에 정렬하는 구조에서 루트 원점과 손목은 다를 수 있어 이 수치만으로 해제 순간이동을 단정할 수 없다. 다음 진단은 해제 전후 Collider 중심, Rigidbody.position, 루트 Transform, 회전 및 첫 FixedUpdate 후 위치를 동일 기준으로 비교해야 한다.
- 자세 원인 미확정: 테스트 씬의 라이터 루트 기본 회전 X=90°이고 양손의 파지 로컬 오프셋은 (0,0,0)이다. 파지 중 로컬 오프셋이 실제 적용된 것은 확인됐으나, 모델의 세로축과 손목 축 관계를 확인하지 않아 점화부가 눕는 이유는 아직 특정하지 못했다. 모델의 Flint Wheel/Fuel Lever 쪽 로컬 축을 기준으로 파지 축 보정을 설계해야 한다.
- 다음 할 일: 해제 진단을 Collider 중심/Rigidbody 기준으로 보강하고, 라이터 모델의 세로축을 검증한 뒤 최소 범위의 파지 회전 보정 계획을 보고해 승인을 받는다. 원인이 확인되기 전에는 자세 오프셋과 해제 위치 동작을 추측해 변경하지 않는다.
- 진단 구현: `LighterInteractionController`에 제한 로그를 보강했다. 파지 직후와 해제 직전·직후에 루트, Transform 기반 Collider 중심, 물리 Bounds 중심, Rigidbody 위치·회전, 무게중심, 손목, 모델 +Y 축과 관 위쪽, Flint Wheel/Fuel Lever의 루트 로컬 위치를 출력한다. 해제 후 처음 두 FixedUpdate에서도 루트/Rigidbody 이동량과 속도를 기록하고, 관 경계 보정 뒤의 상태를 샘플링한다. 키 입력, 파지 포즈, 물리 설정은 바꾸지 않았다.
- PC 진단: 승인받은 Unity 6000.3.10f1 재컴파일은 오류 0건, 기존 `ActionBasedController` 폐기 경고 4건이었다. 사용자가 양손 파지·해제를 수행했고 관련 로그가 출력됐다. 파지 시 Collider 중심과 Rigidbody 무게중심은 손목에 정렬됐다. 모델 +Y 월드축은 대략 `(-0.068, -0.258, 0.964)`로 관 위쪽 `(0,1,0)`을 향하지 않아, 모델 축이 눕는 현상을 뒷받침한다. 해제 후 첫 물리 단계의 루트/Rigidbody 변화는 `(0,0,0)`, 다음 단계는 약 `(0,-0.001,0)`이고 속도는 `(0,-0.098,0)`이었다. 경계 보정은 0이었다. 로그에서는 즉시 물리 순간이동이 재현되지 않았지만 사용자는 화면에서 다른 위치로 이동한 것처럼 보였다고 보고했다. 파지 직후 Collider 중심은 손목과 같았으나 루트 원점은 손목에서 약 11cm 떨어졌다. 루트 원점과 시각 모델 기준점 차이가 화면상 위치 이동처럼 보이는지 후속 수정에서 확인해야 한다.
- Inspector 읽기 전용 확인: 테스트 씬 `/Lighter_FBX` 루트는 Rotation X=90°, Scale=(1.5,1.5,1.5)다. 루트 BoxCollider는 Center=(0,0.075,0), Size=(0.05,0.15,0.035)다. 따라서 로컬 Collider 중심과 루트 원점 사이의 실제 간격은 0.075×1.5=0.1125m이며, 진단 로그의 약 11cm 오프셋과 일치한다. 이 값은 Rigidbody가 순간이동했다는 증거가 아니다. Collider 중심과 무게중심이 손목 위치에서 유지되고 첫 물리 프레임이 중력만 반영했으므로, 현재 로그에선 해제 물리 경로가 안정적이다.
- 승인된 방향 보정 구현: 파지 중 라이터 로컬 세로축(기본 +Y)을 관 위쪽에 맞추는 최소 회전 보정을 `ApplyHeldLighterPose`에 추가했다. 매 프레임 Inspector 파지 회전에서 다시 계산해 회전이 누적되지 않으며, 회전 뒤 Collider 중심을 손목 기준점에 다시 정렬한다. 해제 로그는 루트 원점과 Collider 중심 차이를 분리해서 표시하고, 정밀 로그에 모델 축 오차 각도를 추가했다. 입력, 씬, Rigidbody 설정은 바꾸지 않았다.
- 확인 상태: 구현본 재컴파일은 오류 0건, 기존 `ActionBasedController` 폐기 경고 4건으로 완료했다. Git 상태는 실행 전후 동일했고 씬은 저장하지 않았다. 양손 PC 화면/해제 검증은 대기 중이다. 성공 전까지 임시 진단 코드는 유지한다. [PC 검증 필요] / [VR 검증 필요]
- 확인 상태: PC 런타임 문제는 해결되지 않았다. 원인 후보는 (1) 손목 기준 모델 +Y축 방향 오차, (2) 손목과 모델/Collider 기준점의 약 11cm 오프셋이다. 축과 기준점 보정 후 재검증이 필요하다. Play는 승인 후 정지했고 씬은 저장하지 않았다. [PC 수정 검증 필요] / [VR 검증 필요]

## 2026-11-22 — 라이터 파지 중 급격한 이동 진단 준비

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 한 일: 사용자가 라이터를 손으로 움직일 때 급격히 튀어 관 내부에서 보이지 않고 Inspector 위치가 빠르게 변한다고 보고했다. 승인된 진단 범위에 따라 `LighterInteractionController`에 파지 중 손목·라이터 루트·Collider 중심의 프레임 간 변화, 중심 오차, 회전 변화, Rigidbody 위치/속도, 부모 및 스케일을 이상 변화 시 최대 16회 기록하도록 추가했다. `PcSimulatorHandControls`에는 요청한 손목 이동과 경계 제한 결과, 손 입력/충돌 오프셋, 관 스케일, 경계 계산에 포함된 라이터 Collider bounds를 큰 이동/보정 때 최대 16회 기록하도록 추가했다. 동작 로직과 씬 설정은 변경하지 않았다.
- PC 컴파일: 사용자 승인 후 Unity 6000.3.10f1에서 Assets Refresh를 실행해 스크립트 재컴파일을 확인했다. Console 오류 0건, 기존 `ControllerHandPoseBridge`의 `ActionBasedController` CS0618 경고 4건이다. Play를 시작하지 않았고 씬도 저장하지 않았다. 실행 전후 Git 상태는 동일했다. [PC 컴파일 확인]
- 확인하지 못한 것: 진단 코드를 Play에서 실행하거나 급격한 이동을 재현하지 않았다. 어느 갱신 단계가 원인인지는 미확정이다. [PC 검증 필요]
- 다음 할 일: 별도 승인을 받아 Play를 시작한다. 양손 각각 한 번씩 잡고 천천히 이동한 뒤 문제를 재현해 `[라이터 파지 프레임 추적]`과 `[PC 손 경계 추적]` 로그를 확인한다. 진단 뒤 임시 로그를 제거하고 변경을 다시 검증한다. Quest 3S는 대여 세션에서 확인한다. [VR 검증 필요]
- 확인 상태: Unity 재컴파일 전후 Git 상태는 같고 씬은 저장하지 않았다. [PC 확인]
- 변경 파일: `Assets/Scripts/LighterInteractionController.cs`, `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-22 — PC 손 포즈 급격한 점프 제한

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 확인된 원인: 기존 진단에서 파지 중 손목 포즈가 프레임 사이 약 1m씩 바뀌었고 라이터 루트는 손목을 거의 그대로 따라갔다. 해제 직후와 첫 물리 프레임에서는 큰 Rigidbody 이동이 기록되지 않았다. 따라서 우선 PC 시뮬레이터 손 포즈의 불연속 이동이 라이터의 해제 위치에 전달되는 경로를 제한한다. XR Device Simulator의 `Main/Manipulate Right/Keyboard/space` NullReferenceException은 별도 오류이며 인과관계는 확인되지 않았다.
- 변경: `PcSimulatorHandControls`의 시뮬레이터 손 포즈에 월드 단위 최대 이동 속도 제한을 적용했다. 기본값은 초당 1.5m이며 Inspector에서 조정한다. 첫 포즈는 기존 기준 위치에 맞추고, 그 다음 샘플부터 시간 경과에 따른 최대 거리만 이동한다. PC 에디터 시뮬레이터 입력 경로에만 적용하며 실제 XR 장치 경로와 키 매핑은 변경하지 않았다.
- 진단 로그는 PC 재현 검증까지 임시 유지한다. 파지 후 좌우 이동과 해제 동작이 안정적인지 확인한 뒤 로그를 제거하고 재컴파일한다.
- PC 확인: 코드/문서 변경 단계. Unity 재컴파일 및 Play 재검증 전이므로 동작 성공은 미확인이다. [PC 검증 필요]
- VR 확인: Meta Quest 3S에서 적용 여부와 파지/해제를 확인하지 않았다. [VR 검증 필요]
- 다음 할 일: 별도 승인 후 Unity 재컴파일, 이후 별도 승인 후 Play에서 양손 이동·파지·해제를 직접 테스트한다. 씬은 저장하지 않는다. 테스트 성공 여부와 함께 `simulatedHandMaxSpeed` 기본값이 적절한지 확인하고 임시 진단 로그를 정리한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서와 `docs/VR_CHECKLIST.md`.
- PC 재검증 결과: 재컴파일 오류 0건, 기존 `ActionBasedController` 폐기 경고 4건. Play에서 사용자는 놓는 순간 라이터가 시점 밑이나 다른 위치로 순간 이동한다고 보고했다. `[라이터 정밀 진단]`의 해제 전후 Transform/Rigidbody는 동일했고 첫 물리 단계 이동 0, 다음 단계 약 1mm 하강이었다. 즉 속도 제한만으로 화면 증상은 해결되지 않았고 현재 로그에서는 해제 물리 순간이동이 확인되지 않았다.
- 읽기 전용 기준 위치: Main Camera Transform은 XRRig 자식 기준 `(0.02, 0.05, -1.2)`, Camera Near Clip은 `0.05m`; XRRig 월드 Y는 `0.84m`였다. 해제 시 손목/Collider 중심 Y는 약 `-0.037m`로 카메라보다 월드 Y 기준 약 `0.93m` 낮다. 라이터 루트는 Collider 중심보다 약 `0.113m` 낮다. 카메라 기준 손 포즈나 시각 모델 배치가 화면상 순간이동처럼 보이는 데 영향을 주는지 아직 확정하지 않았다.
- Play는 사용자 승인 뒤 정지했고 씬은 저장하지 않았다. 실행 전후 Git 변경 파일 목록은 동일하다. 임시 진단 로그는 원인 확인 전까지 유지한다. 다음 단계는 카메라 기준 손목·라이터 Renderer bounds·Collider 중심을 동일 프레임에서 비교한 뒤 표시 위치의 원인을 분리한다. [PC 검증 필요] / [VR 검증 필요]

## 2026-11-22 — 라이터 해제 화면 위치 진단

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 한 일: 사용자가 손 포즈 속도 제한 적용 후에도 놓는 순간 라이터가 시점 밑이나 다른 위치로 이동한다고 보고했다. Play를 승인받아 정지하고 Inspector에서 Main Camera Near Clip `0.05m`, Camera Offset 자식 카메라 위치 `(0.02,0.05,-1.2)`, XRRig 월드 Y `0.84m`를 읽었다. 기존 해제 로그는 손목과 Collider 중심이 같고 Transform/Rigidbody 위치 변화가 없음을 보였다.
- 진단 추가: `LighterInteractionController`에서 파지 직후, 해제 직전/직후, 해제 뒤 두 물리 단계에 카메라 위치/전방/근접 클립, 라이터 루트·손목·Collider 중심의 카메라 좌표와 뷰포트 좌표, 활성 Renderer Bounds 중심/크기와 카메라 깊이 범위를 제한 출력한다. 동작 로직, 씬, 프리팹은 변경하지 않았다.
- PC 컴파일: 승인 후 Unity 6000.3.10f1의 Assets Refresh를 실행했다. Console 오류 0건, 기존 경고 4건을 확인했다. Play는 시작하지 않았고 씬은 저장하지 않았다. 실행 전후 Git 상태는 동일하며 `git diff --check`도 통과했다. [PC 컴파일 확인]
- 검증: 새 카메라 진단 로그는 Play에서 아직 실행하지 않았다. [PC 검증 필요]
- 다음 할 일: 별도 승인 후 재컴파일, 별도 승인 후 Play에서 파지 직전/중/해제 및 첫 두 물리 단계 로그를 수집한다. 실제 월드 위치 이동, 카메라 클리핑, Renderer 기준점 오프셋을 구분한 뒤 수정 계획을 별도로 보고한다. 임시 진단 코드는 원인 확인 뒤 제거한다.
- VR: 실제 XR 카메라·손 위치로 확인하지 않았다. [VR 검증 필요]
- Play는 승인 후 정지했고 씬을 저장하지 않았다. 정지 전후 Git 상태는 동일하다.
- 변경 파일: `Assets/Scripts/LighterInteractionController.cs`, 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-22 — 라이터 화면 위치 진단 결과

- 상태: [PC 원인 분류 부분 완료] / [PC 수정 검증 필요] / [VR 검증 필요]
- 사용자가 직접 확인한 증상: 왼손으로 라이터를 든 상태에서 우클릭하면 라이터가 시점 아래로 이동해 보인다. 오른손으로 든 상태에서 `F`로 놓으면 손은 복원되고 라이터는 손 뒤쪽에 떨어져 보이며, 우클릭 뒤에는 다시 시점 아래로 이동해 보인다.
- Console 카메라 로그: Main Camera Near Clip은 `0.05m`였다. 파지 시 렌더러 Bounds 깊이 범위는 약 `0.154–0.227m`로 근접 클립 평면보다 멀어, Near Clip이 직접 원인이라는 증거는 없다. 파지 시 라이터 Renderer의 뷰포트 Y 중심은 약 `-0.032`로 화면 아래 경계에 가깝고, 루트 Y는 약 `-0.190`이었다. 화면 밖 또는 하단에 치우친 파지 포즈가 증상에 기여할 수 있다.
- 해제 시 로그: 라이터 Renderer 중심의 카메라 깊이는 약 `0.548m`, 범위는 `0.512–0.584m`였다. 손목 중심은 Renderer 중심보다 카메라에 약 `9mm` 가까웠고 뷰포트 Y도 더 낮았다. 해제 직후 루트·Collider 중심·Rigidbody 위치는 변하지 않았으며, 첫 물리 단계에서도 이동하지 않고 다음 단계에 중력 방향으로 약 `1mm` 이동했다. 따라서 수집된 로그에서는 실제 물리 순간이동이 재현되지 않았고, 손/모델의 화면상 가림과 상대 위치가 유력한 조사 대상이다. 이는 관찰 로그에 근거한 원인 후보이며 아직 수정 원인으로 확정하지 않는다.
- 완료한 일: 승인된 Play 정지를 수행했다. 정지 전후 `git status --short --branch`의 변경 파일 목록은 동일했고, 씬은 저장하지 않았다.
- 다음 할 일: 별도 계획 승인 뒤 Inspector에서 조정 가능한 손목 기준 라이터 표시 오프셋을 추가하거나 기존 파지 위치 설정을 이용해, 렌더러가 손바닥에 가려지지 않고 Game 뷰 안에 보이도록 최소 수정한다. 이후 양손 파지/해제 및 우클릭 동작을 PC에서 다시 확인한다. 이 단계에서는 아직 동작 코드를 바꾸지 않았다.
- VR 확인: Quest 3S에서 실제 손 가림, 파지 포즈, 해제 위치를 확인하지 않았다. [VR 검증 필요]
- 변경 파일: 이 문서와 `docs/VR_CHECKLIST.md`.

## 2026-11-22 — 라이터 양손 파지 표시 위치 오프셋

- 상태: [PC 검증 필요] / [VR 검증 필요]
- 변경: `LighterInteractionController.HandBinding`에 Inspector 조정 항목 `coffinUpGripOffset`을 추가했다. 왼손과 오른손 값을 각각 설정할 수 있고, 기본 시작값은 관 위쪽으로 `0.04m`이며 Inspector 범위는 `-0.05m`부터 `0.1m`다. 이 오프셋은 손목 기준 Collider 목표 중심에 관의 위쪽 방향으로 더해진다. 라이터의 기본 회전, 손목 추적, Collider 중심 보정, 해제 Rigidbody 복원은 변경하지 않았다.
- 이유: 카메라 로그에서 파지 시 라이터 Renderer 중심이 화면 하단 경계 바깥에 가까운 위치에 있었다. 기본값은 이를 화면 안쪽으로 올려 보기 위한 PC 시작값이며, 손 모양과 가림을 실제 Game 뷰에서 확인해 조정해야 한다.
- 범위: `Assets/Scripts/LighterInteractionController.cs`, `docs/DEVLOG.md`, `docs/VR_CHECKLIST.md`만 수정했다. 씬·프리팹·메타 파일은 수정하지 않았고 씬은 저장하지 않았다.
- PC 컴파일: Unity 6000.3.10f1에서 Assets > Refresh로 재컴파일했다. 오류 0건, 기존 경고 4건을 확인했다. Unity CLI는 현재 Editor 연결 정보를 읽지 못해 에디터 메뉴를 사용했다. Play는 시작하지 않았고 씬을 저장하지 않았다. [PC 컴파일 확인]
- PC 동작 확인: 양손 파지·우클릭 해제·`F` 해제 테스트는 아직 하지 않았다. [PC 검증 필요]
- VR 확인: Quest 3S에서 손 안의 정렬, 손가림, 해제 위치를 확인하지 않았다. [VR 검증 필요]
- 다음 할 일: 별도 승인을 받아 Play를 시작하고 Game 뷰에서 좌우 손 각각 파지해 라이터의 가시성·손바닥과의 정렬·해제 직후 위치와 낙하를 테스트한다. 필요하면 Inspector에서 각 손의 `coffinUpGripOffset`을 조정한다.
- 변경 파일: `Assets/Scripts/LighterInteractionController.cs`, 이 문서와 `docs/VR_CHECKLIST.md`.
- PC 테스트 결과: 사용자는 양손 모두 `F` 해제 뒤 라이터가 시점 아래로 순간 이동해 떨어지고, 마우스 클릭으로 놓을 때는 쥐던 손 뒤쪽으로 순간 이동한다고 확인했다. 4cm 오프셋은 이 증상을 해결하지 못했다. 해당 Play 세션은 정지 동작 도중 UI 자동화가 중단되어 현재 정지 여부를 확인하지 못했다. 씬은 저장하지 않았다. [PC 검증 실패] / [VR 검증 필요]
- 다음 진단: 화면상 파지 위치 조정만으로는 해제 위치 문제가 해결되지 않았다. 다음 단계에서 좌우 클릭 경로와 F 해제 경로의 호출 시점, 해제 프레임의 손목/라이터 Transform·Rigidbody 동기화 순서 및 이후 LateUpdate/FixedUpdate 보정을 비교한다. 원인을 로그로 분리한 뒤 동작 변경 계획을 보고한다.
- 재개 확인: 후속 세션에서 Unity Play가 정지 상태임을 화면으로 확인했다. 씬은 저장하지 않았다.

## 2026-11-22 — 라이터 해제 입력·좌표 추적 진단

- 상태: [PC 컴파일 확인] / [PC 재현 검증 필요] / [VR 검증 필요]
- 한 일: `ReleaseLighter`를 호출하는 입력 원인을 구분하도록 F 키, 좌우 마우스 클릭, XR Grab 취소, 앱 포커스 상실, 컴포넌트 비활성화 경로에 원인 문자열을 전달한다. 해제 입력 직전, 부모 분리 후 Transform 복원, Rigidbody 속성·위치 복원 후, 손 Renderer 복원 후에 프레임/FixedTime, 손목·Transform·Collider 중심과 Bounds·Rigidbody 위치/회전/속도·부모·물리 상태를 기록한다. 해제 후 처음 두 FixedUpdate에는 관 경계 제한 전후 이동량과 같은 좌표를 기록한다. 로그는 해제 시점과 두 물리 단계에만 발생한다.
- 이유: 사용자는 양손 모두 F 해제 시 시점 아래로, 마우스 클릭 해제 시 손 뒤쪽으로 이동한다고 보고했다. 현재 코드에서는 양쪽 입력이 같은 `ReleaseLighter` 메서드로 합쳐지므로 입력 원인, 렌더러 복원 시점, Rigidbody 복원, 관 경계 보정 중 어디서 차이가 생기는지 계측해야 한다.
- 범위: `Assets/Scripts/LighterInteractionController.cs`, 이 문서, `docs/VR_CHECKLIST.md`만 변경했다. 씬·프리팹은 수정하거나 저장하지 않았다. Unity Play는 수정 전 정지 상태로 확인했다.
- PC 컴파일: Unity 6000.3.10f1에서 Assets > Refresh로 재컴파일했다. Console 오류 0건, 기존 경고 4건이다. 실행 전후 Git 상태는 동일했고, Play는 시작하지 않았으며 씬을 저장하지 않았다. `git diff --check`도 통과했다. [PC 컴파일 확인]
- PC 재현: 새 진단 로그로 F와 마우스 클릭 해제를 비교하는 테스트는 아직 하지 않았다. [PC 검증 필요]
- VR 확인: 실제 컨트롤러의 Grab 취소 이벤트와 Quest 3S 파지·해제는 확인하지 않았다. [VR 검증 필요]
- 다음 할 일: 별도 승인을 받아 Play에서 양손 각각 F와 같은 손 클릭으로 해제한다. `[라이터 해제 단계 추적]`, `[라이터 해제 경계 추적]`, `[라이터 카메라 진단]`의 원인·프레임·좌표를 비교한다. 원인 확인 뒤 임시 로그를 제거하고 최소 수정 계획을 보고한다.
- 변경 파일: `Assets/Scripts/LighterInteractionController.cs`, 이 문서와 `docs/VR_CHECKLIST.md`.

### PC 결과 기록 — 해제 위치가 일관되지 않음

- 사용자가 양손으로 시험한 결과: 해제할 때마다 라이터가 제자리에 남거나 손 생성 위치, 손 뒤쪽, 시점 아래쪽으로 옮겨져 보이는 등 결과가 서로 달랐다. 따라서 해제 위치 문제는 해결되지 않았다. [PC 검증 실패]
- Unity Play는 승인에 따라 정지했고, 정지 상태를 Game 뷰 및 회색 Play 버튼으로 확인했다. 씬은 저장하지 않았다. 작업 전후 `git status --short`의 파일 목록은 같았다.
- Console에서 확인 가능한 해제 단계 로그는 키보드 F로 오른손이 놓은 한 사례였다. 해제 전 스냅샷은 프레임 `17667`, `FixedTime=61.660`, 손목 `(0.1285,-0.0375,-0.8563)`, 루트 Transform `(0.1285,-0.1100,-0.8563)`, Collider 중심 및 Rigidbody 위치 `(0.1285,-0.0250,-0.8563)`였다. Rigidbody는 해당 스냅샷에서 Kinematic/중력 꺼짐 상태였다. 루트 원점과 Collider 중심은 약 `8.5cm` 차이가 나므로 루트만 보면 화면상 위치를 잘못 해석할 수 있다.
- 선택한 한 건은 해제 전/부모 분리 전 단계 로그다. 화면에서 보고된 모든 서로 다른 낙하 결과에 대응하는 입력별 로그와 전체 후속 단계 로그를 확보하지 못했다. 그러므로 이 값만으로 위치 변화 원인을 특정하지 않는다. CUA가 추가 로그 행을 선택하던 중 사용자 입력 감지 상태를 반환해 Unity UI 조작을 중단했다.
- 다음 단계는 추가 Play를 시작하지 않고, 프로젝트 코드에서 해제 이후 Transform/Rigidbody를 바꾸는 모든 경로(경계 제한, FixedUpdate, 손 Renderer 복원, 다른 파지 컴포넌트)를 정적으로 추적해 로그 단계와 대조하는 것이다. 원인이 특정되면 변경 파일과 영향 범위를 먼저 제안하고 승인을 받은 뒤 최소 수정한다.
- 진단 코드는 원인 확인 후 제거한다. PC 수정 동작은 검증되지 않았으며 Quest 3S 검증도 남아 있다. [VR 검증 필요]

## 2026-11-22 — 라이터 파지·해제 물리 포즈 동기화

- 상태: [PC 재컴파일 완료] / [PC 동작 검증 필요] / [VR 검증 필요]
- 확인된 코드 경로: 파지 중 `LateUpdate`가 손 기준으로 Rigidbody가 있는 Transform을 직접 갱신한다. 테스트 씬 Rigidbody는 보간을 사용한다. 해제 전 스냅샷 한 건에서 Transform과 Rigidbody 좌표가 약 8.5cm 달랐으며, 여러 해제 시점에서 결과가 바뀐다는 사용자 보고도 있다. 전체 입력 경로의 로그는 확보되지 않아 보간이 근본 원인인지 아직 검증 전이다.
- 변경: `LighterInteractionController`가 파지 직전 Rigidbody 보간 설정을 저장하고 파지 중에는 보간을 끈다. 손에 붙인 포즈를 적용한 직후와, 해제 시 부모·Transform·Rigidbody의 월드 포즈를 맞춘 직후 `Physics.SyncTransforms()`를 한 번씩 호출한다. 이후 기존 Kinematic/중력/충돌/충돌 감지 모드를 복원하고 원래 보간 설정도 되돌린다. 파지/해제 입력, 손목 포즈, 관 경계 계산은 바꾸지 않았다.
- 진단: 해제 단계 로그에 현재 Rigidbody 보간 설정을 표시한다. 입력별 재검증이 끝날 때까지 제한 진단 로그는 유지한다.
- 범위: 스크립트와 개발/VR 검증 문서만 수정했다. 씬·프리팹·메타 파일은 수정하거나 저장하지 않았다. Unity 재컴파일 및 Play는 이 단계에서 실행하지 않았다.
- PC 재컴파일: 승인 후 Unity 6000.3.10f1에서 Assets > Refresh를 실행했다. Console 오류 0건, 기존 `ControllerHandPoseBridge`의 `ActionBasedController` 폐기 경고 4건이다. Play를 시작하지 않고 씬도 저장하지 않았다. 실행 전후 Git 상태 파일 목록은 같고 `git diff --check`도 통과했다. [PC 재컴파일 완료]
- 확인하지 못한 것: 양손 각각 F/마우스 클릭 해제, 해제 뒤 경계 보정, Quest 3S 물리는 확인 전이다. [PC 검증 필요] / [VR 검증 필요]
- 다음 할 일: 별도 승인을 받아 PC Play에서 양손 F/클릭 해제를 비교한다. 정상 기준은 해제 포즈에서 Transform과 Rigidbody가 일치하고, 첫 물리 프레임 전후 위치 변화가 경계 보정 또는 중력으로 설명되며, 해제 위치가 시점·손 시작 위치로 순간 이동하지 않는 것이다.

### PC 재검증 메모 — 마우스 클릭 해제 때만 화면 위치 변화

- 사용자는 마우스 클릭으로 놓을 때 라이터가 손이 처음 생성된 위치쯤으로 이동해 보이고, 이 현상은 마우스 클릭 해제에서만 나타난다고 보고했다. [PC 수정 검증 필요]
- 활성 테스트 프리팹 설정은 `VG_CP_Unity.XRInteraction` 프로파일을 사용한다. 프로젝트의 `VG_CP_Common.Mouse` 프로파일은 테스트 프리팹에 연결되어 있지 않아, VirtualGrasp 마우스 손 컨트롤러와의 충돌은 현재 근거로 지지되지 않는다.
- 코드 순서상 클릭 해제는 `LighterInteractionController.Update()`에서 처리되고, `PcSimulatorHandControls.LateUpdate()`는 그 뒤 같은 프레임의 `Mouse.delta`로 카메라 회전을 적용한다. 따라서 월드 포즈가 유지되어도 카메라 시점이 바뀌어 라이터가 화면에서 옮겨진 것처럼 보일 수 있다. 이는 유력한 원인 후보이며 월드 좌표 연속성은 아직 확인되지 않았다.
- 변경: `PcSimulatorHandControls.RotateCamera()`에서 좌우 마우스 버튼이 눌린 프레임에는 카메라 회전을 건너뛴다. 클릭 해제와 같은 프레임에 시점이 움직여 화면 위치가 바뀌는 경로를 분리한다. 손 입력 키, VR 입력, 라이터 월드 포즈와 경계 처리는 바꾸지 않았다.
- 기존 해제 카메라 진단은 클릭 입력 시점 뒤의 카메라 변화를 기록하지 않는다. 따라서 이 수정은 원인 후보에 대한 PC 검증 대상이며, 월드 좌표 연속성을 해결했다고 아직 단정하지 않는다.
- Unity Play 정지 상태에서 승인된 Assets > Refresh를 실행했다. Console 오류 0건, 기존 `ControllerHandPoseBridge`의 `ActionBasedController` 폐기 경고 4건을 확인했다. 씬은 저장하지 않았고, 재컴파일 전후 Git 상태 파일 목록은 같았다. [PC 컴파일 확인]
- 클릭 프레임 시점 회전 억제의 실제 동작과 해제 월드 위치 연속성은 Play에서 아직 확인하지 않았다. [PC 검증 필요] Quest 3S에서도 확인하지 않았다. [VR 검증 필요]

## 2026-11-22 — 라이터 파지 점프와 F 해제 추가 진단

- 사용자는 마우스 클릭 해제는 정상으로 보였지만 `F` 해제 시 라이터가 시점 아래 또는 손 위치로 순간이동하고, 파지 중 입력이 없는데 라이터가 앞으로 튀어나온다고 보고했다. [PC 검증 실패]
- 코드 확인: 마우스 클릭과 `F`는 모두 `ReleaseLighter()`를 호출한다. 카메라 처리에서는 클릭 프레임의 마우스 회전만 억제하고 `F` 프레임은 억제하지 않아, 화면상 이동 가능성을 좌표 이동과 구분할 추가 계측이 필요하다.
- Console의 한 파지 사례에서 손목 `(0.112,-0.132,-0.002)`, Collider 중심 `(0.112,-0.092,-0.002)`, 루트 `(0.112,-0.204,-0.002)`가 기록됐다. Collider 중심은 설정된 4cm 관 위쪽 오프셋과 맞지만 루트와 Collider 중심은 약 11.2cm 차이다. 해제 후 한 경계 로그의 보정량은 0이었다. 이 자료는 보고된 모든 순간이동의 원인을 확정하지 않는다.
- 기존 파지 이상 로그는 파지 포즈를 적용한 뒤 기준점을 초기화하므로 획득 순간의 첫 점프를 비교하지 못했다.
- 변경: `LighterInteractionController`에 파지 전, 부모 변경 후, 파지 포즈 적용 직후와 첫 3회 LateUpdate의 제한 좌표 추적을 추가했다. 손목·라이터 루트·Collider/Bounds 중심·회전·스케일·Rigidbody·카메라·마우스 이동량을 기록한다. `PcSimulatorHandControls`에는 클릭 억제 프레임과 `F` 입력 프레임의 카메라 회전 전후 및 마우스 이동량을 최대 8회 기록하도록 추가했다. 동작 로직은 바꾸지 않았다.
- 변경 파일: `Assets/Scripts/LighterInteractionController.cs`, `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서, `docs/VR_CHECKLIST.md`. 씬·프리팹은 수정하거나 저장하지 않았다. 현재 Unity 화면은 Play 정지 상태다.
- 승인 후 Unity 6000.3.10f1에서 Assets > Refresh를 실행했다. Console 컴파일 오류 0건, 기존 `ActionBasedController` 폐기 경고 4건이다. Play는 시작하지 않았고 씬을 저장하지 않았다. 재컴파일 전후 Git 상태 파일 목록은 같으며 `git diff --check`도 통과했다. [PC 컴파일 확인]
- 새 진단 로그의 런타임 동작은 아직 확인하지 않았다. [PC 검증 필요] Quest 3S 입력·파지·해제도 확인하지 않았다. [VR 검증 필요]
- 다음 할 일: 별도 Play 승인을 받은 뒤 Game 뷰에서 라이터를 잡고 입력 없이 잠시 기다린 후 `F`로 해제하고, 다시 클릭 해제를 비교한다. `[라이터 파지 전이 추적]` 및 `[PC 파지·해제 시점 추적]` 로그로 파지 이동이 루트/손목/카메라 중 어디에서 발생하는지 분리한다.

### 진단 런타임 결과 — 파지 접촉점 이동과 손목 재기준화

- 사용자는 양손 반복 테스트에서 라이터가 파지 후 앞으로 이동하거나 멈추고, 놓을 때 정상 낙하·손의 뒤로 밀림·다른 위치처럼 보이는 결과가 섞여 나온다고 확인했다. [PC 검증 실패]
- 오른손 파지 예시(프레임 7577): 파지 포즈 적용 전 손목은 `(0.1501,-0.1320,-0.1742)`에서 변하지 않았고 마우스 이동은 `(0,0)`이었다. 적용 전 라이터 루트는 `(0.0933,-0.2500,-0.0652)`, 적용 후 루트는 `(0.1501,-0.2045,-0.1742)`였으며 Collider 중심 이동도 `(0.0569,0.0455,-0.1090)`로 같았다. 약 13.3cm 이동은 카메라나 손이 아니라 `ApplyHeldLighterPose()`의 Collider 중심을 손목 기준 목표점으로 옮기는 단계에서 발생했다.
- F 입력 예시(프레임 2444): 마우스 이동량 `(0,0)`, 카메라 회전 전후 `(1.60,357.68,0)`로 같았다. 따라서 이 캡처의 F 해제 이동은 시점 회전으로 설명되지 않는다.
- 같은 F 해제 예시에서 라이터 루트는 해제 후 물리 단계 동안 약 `(0.1604,-0.2043,0.6166)`에 유지된 반면, 손목은 해제 직후 `(0.1604,-0.1318,0.6166)`에서 다음 물리 단계에 `(0.1285,-0.0459,-0.2658)`로 약 0.88m 바뀌었다. 클릭 해제 예시에서도 해제 후 손목 좌표가 크게 달라지고 라이터 루트는 대체로 유지됐다. 이 현상은 PC 손의 추적 기준 포즈 복귀가 손이 밀린 것처럼 보이게 할 가능성을 뒷받침한다.
- 현재 테스트 캡처만으로 사용자에게 보인 모든 낙하 위치 변화를 설명하지는 못한다. 일부 사례에서는 해제 후 라이터 월드 좌표가 안정적이었으므로, 화면상 이동과 실제 월드 좌표 이동을 계속 구분해 검증한다.
- Unity 화면에서 Play는 정지 상태로 확인됐다. 씬은 저장하지 않았고, 테스트 전후 Git 변경 파일 목록은 같았다.
- 승인된 수정: 파지 직전 Collider 중심과 기존 Inspector 목표점의 차이를 손목 로컬 오프셋으로 저장해 파지 포즈마다 보존한다. PC 해제 시 현재 손목 위치에서 이동·충돌 오프셋을 제외한 기준 포즈를 역산하고, 마지막 XR Device Simulator 입력값에 맞춰 입력 원점을 재기준화한다. 실제 XR 장치가 활성화된 경우 재기준화 함수는 변경 없이 종료한다.
- 변경 파일: `Assets/Scripts/LighterInteractionController.cs`, `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서, `docs/VR_CHECKLIST.md`. 씬·프리팹·기존 `.meta`는 수정하지 않았다.
- Unity 6000.3.10f1에서 첫 Refresh 때 `gripCollider` 중복 선언(CS0128)이 확인되어 같은 함수의 기존 변수를 재사용하도록 중복 선언 한 줄을 제거했다. 재실행한 Refresh 후 컴파일 오류 0건, 기존 `ControllerHandPoseBridge`의 `ActionBasedController` 폐기 경고 4건을 확인했다. Play는 시작하지 않았고 씬은 저장하지 않았다. 재컴파일 전후 Git 변경 파일 목록은 동일하다. [PC 컴파일 확인]
- 현재 상태: 구현 및 컴파일 확인 완료, 파지·해제 런타임 확인 전이다. [PC 검증 필요] / [VR 검증 필요]
- 다음 할 일: 별도 Play 승인을 받은 뒤 양손 파지 대기·F 해제·각 손 클릭 해제를 비교한다. Console의 접촉 오프셋, 재기준화 적용 여부, 해제 후 두 물리 단계 좌표를 확인한다.

## 2026-11-22 — 라이터 클릭 해제 손목 점프 보정

- Unity Editor 로그의 오른손 마우스 클릭 해제 사례(프레임 10472)에서 라이터 Transform/Rigidbody 월드 위치는 해제 직후와 이후 물리 단계에서 유지됐고, 관 경계 보정은 0이었다. 같은 사례에서 손목은 해제 직후 `(0.1285, -0.0375, -0.5191)`에서 다음 물리 단계에 `(0.0633, -0.0901, -1.0400)`으로 약 0.53m 이동했다. 재기준화 함수가 성공을 반환했어도 다음 추적 샘플에서 손목이 크게 바뀌는 경로가 확인됐다. [PC 원인 확인]
- 파지 중 기록 한 건에서는 손목이 Y축으로 0.212m 이동했고 라이터 루트도 같은 양만큼 이동했다. 손목 기준 라이터 변화와 Collider 중심 오차는 0이었다. 이 기록은 라이터가 손을 따라간 사실을 보여주며, 시뮬레이터의 원시 추적값과 의도한 입력 중 어느 쪽이 손목 이동을 만들었는지는 기존 로그만으로 분리되지 않았다. [PC 원인 부분 확인]
- 변경: `PcSimulatorHandControls`가 해제 때 마지막 캐시 포즈로 즉시 오프셋을 계산하지 않고, 다음에 도착하는 새 추적 샘플에 해제 손목 위치를 맞추도록 재기준화를 예약한다. 라이터를 든 동안 추적 입력값, 초기 오프셋, 경계 적용 전후 위치, 키보드/충돌 오프셋을 손마다 최대 16건의 에디터 전용 로그로 기록한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서, `docs/VR_CHECKLIST.md`. 씬·프리팹은 수정하거나 저장하지 않았다. 기존 작업 트리 변경은 보존했다.
- Unity 6000.3.10f1에서 승인된 Assets > Refresh를 실행했다. 컴파일 오류 0건, 기존 `ControllerHandPoseBridge`의 `ActionBasedController` 폐기 경고 4건을 확인했다. Play를 시작하지 않았고 씬을 저장하지 않았다. 작업 전후 Git 변경 파일 목록은 같았다. [PC 컴파일 확인]
- 현재 상태: 코드 변경과 컴파일 확인 완료, 런타임 검증 전이다. [PC 검증 필요] / [VR 검증 필요]
- 다음 할 일: 별도 Play 승인을 받아 양손 파지 중 입력 변화와 마우스 클릭 해제 후 손목 연속성을 확인한다. PC에서 통과한 뒤에도 Quest 3S 검증 전까지 VR 완료로 처리하지 않는다.
# 2026-11-22 — 라이터 파지 흔들림·클릭 해제 진단 보강

- 기존 런타임 기록에서 파지 중 라이터는 손목 앵커와 같은 거리만큼 움직였고, 앵커 기준 라이터 이동은 0으로 기록됐다. 반면 손목 자체가 크게 이동한 프레임이 있어 입력 포즈 경로를 더 확인해야 한다.
- 기존 PC 입력 포즈 로그는 라이터 경계 콜라이더가 등록된 동안에만 기록되어, 클릭 해제 후 재기준화를 소비하는 다음 입력 샘플을 놓칠 수 있었다. 재기준화 예약·소비 로그를 경계 등록 여부와 무관하게 기록하도록 바꾸고, 손마다 총 16건으로 제한했다.
- 파지 중 라이터 로그의 이동 민감도를 4cm에서 5mm로 낮추고 회전 기준도 2도로 낮췄다. 시점 위치·회전, 시점 기준 Collider 좌표, 마우스 delta를 함께 기록해 화면 방향 이동과 실제 월드 이동을 비교할 수 있게 했다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, `Assets/Scripts/LighterInteractionController.cs`, `docs/DEVLOG.md`, `docs/VR_CHECKLIST.md`. 씬·프리팹 및 동작 로직은 수정하지 않았다.
- 확인: Unity 6000.3.10f1의 Assets > Refresh로 스크립트 재컴파일을 실행했다. 컴파일 오류 0건, 기존 `ActionBasedController` 폐기 경고 4건을 확인했다. Play를 시작하지 않았고 씬은 저장하지 않았다. 실행 전후 Git 상태의 파일 목록은 같았다. [PC 컴파일 확인]
- 현재 상태: 진단 코드 컴파일 완료. PC 런타임 입력 확인은 남아 있다. [PC 검증 필요] / [VR 검증 필요]
- 다음 할 일: 별도 Play 승인을 받아 좌우 손으로 파지·대기·마우스 클릭 해제를 반복하고 `[PC 손 재기준화 예약]`, `[PC 손 입력 포즈 추적]`, `[라이터 파지 프레임 추적]`을 확인한다. 입력부터 최종 위치까지 원인이 확인된 뒤 별도 단계에서 최소 수정한다.

## 2026-11-22 — 라이터 해제 재기준화 경계 순서 수정

- PC 테스트에서 양손의 파지 흔들림과 간헐적 해제 점프가 다시 보고됐다. 오른손 클릭 해제 프레임 8419의 손목 목표는 Z `-0.4904m`였으나, 다음 프레임 재기준화 입력에서 이동 오프셋을 뺀 중간 위치 Z `-1.1121m`에 관 경계가 먼저 적용되어 손목이 Z `-1.0400m`로 이동했다. 해당 사례의 라이터 Transform/Rigidbody는 해제 위치에 유지되어 손목의 경계 점프가 화면상 상대 이동을 만들었다. [PC 원인 확인]
- 수정: 재기준화 입력에서만 키보드·충돌 오프셋을 다시 더한 최종 손 위치에 플레이 영역·관 경계를 적용한다. 경계와 이동 제한을 거친 최종 위치에서 오프셋을 빼 기준 추적 위치를 저장해 LateUpdate에서 같은 오프셋을 한 번만 복원한다. 일반 추적 및 입력 동작은 유지한다.
- 진단 보완: 파지 진단은 5mm 이동·2도 회전 감도를 유지하되 최소 0.25초 간격으로 출력하고, 출력 사이 누적 이동을 다음 로그에서 비교한다. 한 파지당 최대 16건 제한도 유지한다.
- 변경 파일: `Assets/Scripts/PcSimulatorHandControls.cs`, `Assets/Scripts/LighterInteractionController.cs`, 이 문서, `docs/VR_CHECKLIST.md`. 씬·프리팹은 수정하지 않았다.
- Unity는 수정 전에 이미 Play 정지 상태였다. 승인된 Assets > Refresh 재컴파일에서 오류 0건, 기존 `ActionBasedController` 폐기 경고 4건을 확인했다. Play는 시작하지 않았고 씬은 저장하지 않았다. 재컴파일 전후 Git 파일 목록은 같았다. [PC 컴파일 확인]
- 현재 상태: 코드 컴파일 완료, 수정 후 PC 런타임 검증은 남아 있다. [PC 검증 필요] / [VR 검증 필요]
- 다음 할 일: 별도 Play 승인을 받은 뒤 양손으로 각각 파지·대기·마우스 클릭 해제를 반복한다. 손목 최종 위치가 해제 직전 위치에서 이어지는지, 라이터가 손목을 따라 안정적으로 유지되는지 확인하고 실제 XR은 Quest 3S에서 별도 검증한다.

## 2026-11-22 — 라이터 파지 포즈·해제 표시 안정화

- PC 테스트에서 파지 순간 라이터가 손목 기준으로 밀리고 X축 음의 방향으로 이동하는 현상, 파지 중 떨림, 클릭 해제 시 손이 시작 위치로 돌아가 보이는 현상이 보고됐다. 기존 로그에는 파지 후 Transform이 손을 따라 움직이는 동안 Kinematic Rigidbody 좌표가 이전 포즈에 남는 사례가 있어 화면 포즈와 물리 포즈 불일치를 확인했다. [PC 원인 확인]
- 수정: 파지 순간의 실제 라이터 루트 위치와 회전을 손목 로컬 포즈로 캡처한다. 라이터를 손목 자식으로 재부모화하거나 저장된 Inspector 목표 위치로 순간 이동시키지 않고, 캡처 포즈를 손목 기준 월드 포즈로 갱신한다. 같은 LateUpdate에서 Kinematic Rigidbody 좌표도 Transform과 동기화한다.
- 클릭 해제: PC 시뮬레이터 재기준화가 첫 입력 포즈에 적용될 때까지 손 Renderer를 숨긴 뒤, 대기 상태가 해제된 LateUpdate에서 원래 Renderer 상태를 복원한다. 컴포넌트 비활성화·앱 포커스 상실 시에는 숨김 상태가 남지 않도록 즉시 복원한다.
- 변경 파일: `Assets/Scripts/LighterInteractionController.cs`, `Assets/Scripts/PcSimulatorHandControls.cs`, 이 문서, `docs/VR_CHECKLIST.md`. 씬·프리팹은 수정하거나 저장하지 않았다. 기존 변경 및 미추적 파일은 보존했다.
- Unity 6000.3.10f1 컴파일과 Play 재검증은 아직 수행하지 않았다. [PC 검증 필요] / [VR 검증 필요]
- 다음 할 일: 별도 컴파일 승인을 받은 뒤 오류를 확인하고, 별도 Play 승인을 받아 양손으로 파지·정지·클릭 해제를 반복한다. 파지 순간 루트 좌표가 연속인지, 정지 중 Transform/Rigidbody 좌표가 일치하는지, 해제 뒤 손이 재기준화 위치에서 복원되는지 확인한다. Quest 3S 검증은 별도 수행한다.

## 2026-11-22 — 라이터 파지 세로축 정렬 복구

- 직전 파지 안정화에서 클릭 순간의 자세를 보존하도록 바꾸며 `alignLongAxisToCoffinUp` 설정의 실제 축 보정 적용이 빠졌다. 그 결과 바닥에서 누운 자세가 파지 자세로 유지되는 문제가 보고됐다.
- 수정: 파지 시작 때 한 번만 `lighterLongitudinalLocalAxis`를 관 위쪽에 맞춘다. 회전 전 Collider 중심의 월드 위치를 보존한 뒤 손목 기준 위치·회전을 캡처하므로 파지 중 매 프레임 회전 정렬을 반복하지 않는다.
- 변경 파일: `Assets/Scripts/LighterInteractionController.cs`, 이 문서, `docs/VR_CHECKLIST.md`. 씬·프리팹은 수정하거나 저장하지 않았다.
- 재컴파일과 PC 파지 화면 확인은 아직 하지 않았다. [PC 검증 필요] Quest 3S 확인도 남아 있다. [VR 검증 필요]
- 다음 할 일: 별도 재컴파일 승인 후 오류를 확인하고, 별도 Play 승인 후 좌우 손으로 파지해 모델 세로축과 관 위쪽 정렬, Collider 중심의 파지 순간 이동 여부를 확인한다. Console의 `[라이터 정밀 진단]`에서 `축오차`가 0도에 가까운지도 본다.
