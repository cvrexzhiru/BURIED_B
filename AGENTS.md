# BURIED(뷰리드) 개발 규칙

## 프로젝트 사실
- VR 1인칭 탈출 생존 퍼즐 공포 게임. 나무 관 안에서 깨어나며, 플레이어는 이동 불가, 시선과 손 상호작용만 가능하다.
- Unity 6 (URP), XR Interaction Toolkit, VirtualGrasp (Gleechi) SDK, Free Pack - VR Hands
- 대상 기기: Meta Quest 3S (컨트롤러). 개발 중에는 XR Device Simulator 사용(EditorOnly 태그로 빌드에서 제외).
- Unity 버전: 팀 전원 6000.3.10f1. 다른 버전(예: 6000.4)으로 열지 않는다.
- 활성 씬(개발·빌드 기준): Assets/Scenes/SampleScene_WorldFramePrototype.unity (2026-12-07부터, 빌드 목록 0번). 기존 Assets/Scenes/SampleScene.unity는 빌드 목록에 비활성으로 남긴 참고용 씬이다. Assets/_Recovery/는 건드리지 않는다.
- 기존 스크립트 (Assets/Scripts): GameFlowManager(게임 상태: 시작화면→깨어남→플레이→실패/탈출, 탈출 엔딩), ScreenFader(카메라 부착 검은 화면·눈꺼풀·전체 화면 색 덮개, 실행 중 생성), EyeOpeningEffect(눈 뜨기 곡선), OxygenManager, EndHandler, LighterController, LighterInteractionController(손으로 쥐는 물체 공용: 라이터·망치, 한 손에 하나), LighterGripPoseController, ControllerHandPoseBridge(VR 머리·손 보정, step13 수정: 앉거나 서서 플레이하면 몸 기준을 눕혀 정면 = 관 위쪽, 실제로 누우면 그대로. step16: 눕히는 각도를 양철통 위치에서 구해 정면을 보면 화면 아래쪽에 양철통 윗부분이 보임(시선 높이 약 36도, LyingStartView)), PcSimulatorHandControls(PC 시점·손, 시작·눈 뜰 때 VR과 같은 구도로 화면 아래쪽에 양철통 윗부분이 보이게 고개를 듦(약 -26도), 양철통이 없으면 -85도로 뚜껑을 올려다봄), LyingStartView(step16 공용: 양철통이 보이는 높이로 누운 시작 시선 높이 계산), PhysicsHand(미사용), HammerStrike(망치 타격 판정), BreakableCoffin(관 뚜껑 타격·파괴, step13: 3번째 타격부터 뚜껑 1.2cm 처짐·판자 조각, 금은 뚜껑 UV·텍스처에서 읽은 나뭇결을 따라 쪼개지고 칠수록 벌어짐·가로 금은 판자 이음매에서 멈춤·금 사이로 빛은 새지 않음), HammerObjective(망치 등장·안내 문구 시점), HintPresenter(안내 문구), UiTextSettings(문구 언어·한글 폰트), WorldTextPanel(World Space 문구 판 도우미), HammerSwingPc(PC 테스트용 망치 휘두르기 동작, 에디터 전용), HammerSwingVr(VR 망치: 손에 맞춰 쥐기, 뚜껑에서 쥔 곳 기준으로 머리가 막힘, 타격 반동·소리·진동), DropSettle(놓으면 손 움직임을 이어받아 떨어지고 서 있으면 넘어져 눕기), CombinationLockPuzzle(양철통 번호 자물쇠: 손 대면 안내, A/X·B로 번호판, VR은 A/X▲·B/Y▼·썸스틱, PC는 클릭, 썸스틱 누르기·B로 닫기, 세 자리를 모두 바꾸고 1.5초 멈췄는데 틀리면 빨간 "틀렸다"·흔들림·소리·진동, 맞으면 통 열림·망치 낙하), DevSelfTests(에디터 전용 자동 점검, `#if UNITY_EDITOR`, 메뉴 `BURIED > 자동 점검`에서 Play 중 실행 → `[자동 점검]` 줄을 Editor.log에 남김, AI가 로그로 판정. `0. 전체 한 판 점검`은 타이틀에서 실행하면 시작→라이터→자물쇠(DevSolve)→관 6번→밤의 묘지→탈출→타이틀 복귀까지 약 1분 동안 자동으로 돌며 1·2·3·5·7·9·9a·9d·9f를 함께 실행하고 마지막에 단계별 결과를 남김, 긴 점검은 DevRunHost(DontDestroyOnLoad)가 돌림), BuriedFx(step10 소리·효과 공용: 씬 로드 때 효과 컴포넌트 부착, Resources/BuriedFx 재질, 코드로 만든 소리, 모든 소리 설정 음량 따름), LighterFlameFx(step11 라이터 불빛 일렁임·움직이면 불꽃이 휘고 잠깐 약해짐·남은 20초 불안정·작은 연기·PC 설정에서만 불빛 그림자, 값은 셰이더 BURIED/Lighter Flame의 _Lean·_HeightMul·_Unsteady로), LighterIgnitionFx(라이터 칙(점화 소리 딸깍 2번)·짧은 스파크·번쩍임·불 타는 소리(고르게 타는 불↔남은 20초부터 약하게 일렁이는 불)), CoffinWoodFx(step13 관 나무 재질을 Resources/BuriedFx/M_CoffinWood(SimpleLit, CC0 Planks024C로 만든 _Project/Art/CoffinWood 텍스처)로 바꿈, 맞은 자리 흠집(M_CoffinDent), 2번째 타격부터 흙이 흘러내림·부서질 때 쏟아짐, 선택 소리 wood_creak·soil_trickle), CoffinHitDebris(관 타격 나무 가루·잔조각·먼지 입자와 나무 타격음, 관 바닥 판 충돌), LighterDustFx(step14 라이터 불빛 근처 먼지, 불 켜졌을 때만·최대 48개), ViewVignette(step14 평소 화면 가장자리 아주 약하게 어둡게, 후처리 아닌 캔버스 그림, 플레이 중만), CoffinOutsideFx(관이 부서지면 Resources/BuriedFx/P_CoffinOutside(밤의 묘지 구덩이, Kenney Graveyard Kit CC0)를 켜고 밤하늘 M_NightSky·달빛으로 바꿈, 3초 뒤 탈출 엔딩, 프리팹은 에디터 메뉴 BURIED > 개발 씬 > 관 밖 묘지 프리팹 만들기(BuriedOutsideBuilder)로 다시 만듦), TinCanClack(양철통 '탁', 플레이 중만), AmbientSoundscape(상황별 숨소리(깨어남 groan·calm·tense·gasp·친 직후 effort·실패 마지막 gasp)와 심장 소리, 산소 반응), BuriedSfx(사용자가 고른 소리 원본(`Assets/_Project/Audio/Source/*.mp3`, 빌드 제외 보관용)을 잘라 둔 조각 Resources/BuriedSfx/Cut/*.wav를 "종류_번호"로 묶어 불러옴, 없으면 코드 소리), DevAudioProbe(에디터 전용 소리 출력 진단, 자동 점검 4), TinCanSway(양철통 흔들림: 천장 판 축 진자, HandBlockers.Contact로 밀림, 최대 12도·1.5초 잦아듦·관 벽 안, 번호판 열림·뚜껑 열리는 중 멈춤, Hit 이벤트는 나중 소리용, 실행 순서 34600), HandBlockers(손·든 물체 장애물 계산, 정적 클래스: 손가락 뼈·든 물체 Collider 점을 상자 밖으로 밀어냄, 직전 위치 쪽 면으로, 20cm 넘으면 통과), TinCanBlocker(씬 로드 때마다 양철통에 붙어 몸체(꽉 찬 상자)·뚜껑·걸쇠·자물쇠를 장애물로 등록), TinCanChain(양철통 천장 판·고리 체인을 실행할 때 코드로 만듦, 판은 뚜껑 안쪽면에 고정·체인은 판과 통 윗면을 매 프레임 이음, 실행 순서 34700), TitleMenu(타이틀 메뉴: 게임 시작·설정(전체 음량)·종료(확인 창), GameFlowManager가 실행할 때 붙임, 메뉴가 떠 있는 동안 BlocksHandInput으로 PC·시뮬레이터 손 이동을 막음), GameAudioSettings(전체 음량 저장·적용, PlayerPrefs `BURIED.MasterVolume`, AudioListener.volume = 전체 음량 × 연출용 SceneFade(탈출 때 0, 씬을 다시 불러오면 1, 저장 안 함)), ShapeCodeClues(판마다 번호 생성, 관 안 도형·숫자 그림을 그려 붙이고 라이터 불꽃 위치를 셰이더 BURIED/ClueReveal에 넘김, 에디터 F9 시험 불빛). 팀원 에셋 스크립트: `Assets/_Project/Scripts/HangingTinCanController.cs`(양철통 바닥 뚜껑 열림)
- 이후 단계(단서·자물쇠·망치·관 파괴)는 GameFlowManager.State와 StateChanged 이벤트를 기준으로 동작하고, 탈출은 GameFlowManager.TriggerEscape()로 알린다.
- 에디터 도구 (Assets/Editor): BuriedDevSceneSetup(`BURIED > 개발 씬` 메뉴: 1 개발 씬 설정, 2 점검, 3 게임 흐름 오브젝트 추가, 4 망치·관 파괴·탈출 오브젝트 추가), BuriedHammerModelSetup(`BURIED > 개발 씬 > 5. 망치 모델 적용`: 다운받은 망치 모델 불러오기 설정·재질·씬 교체, `6. 망치 쥐는 자세·휘두르기·타격·떨어짐 설정`, `7. 시점 범위·산소 결핍 시야 효과 설정`, `8. 한국어 문구·한글 폰트 설정`), BuriedTinCanSetup(`9. 양철통 자물쇠·망치 넣기 (6단계)`: 양철통 배치·크기(뚜껑 아래 7.2cm에 매닮), 망치를 통 아래에 숨김, 자물쇠 연결, 원래 연결 막대 Ceiling_Mount 숨김·TinCanChain 연결), BuriedHammerVrSetup(`11. 망치 VR 휘두르기·타격감 설정`), BuriedClueSetup(`10. 도형·숫자 단서 넣기 (6단계)`: 뚜껑·양 벽·양철통 앞면에 단서 판, 자물쇠 번호 연결, 라이터 산소 추가 소모 0.1), BuriedQuestSetup(`BURIED > Quest 빌드 설정` 메뉴: Quest 권장 설정 적용·점검), GleechiHandMeshSplitter, GleechiHandVariantBuilder
- VR 머리·손 보정(2026-12-08, ControllerHandPoseBridge): 머리는 좌우 방향만 관 발 쪽에 맞추고 기울기는 실제 중력을 따른다. 2026-12-16부터 앉거나 서서 플레이하면 몸 기준을 눕혀 정면 = 관 위쪽(누운 자세, 2026-12-17부터 90도 대신 양철통 윗부분이 화면 아래쪽에 보이는 각도), 보정 순간 헤드셋이 이미 위를 보면(실제로 누움) 눕히지 않는다(`lyingView` 자동/항상/끔). 손 위치는 실제 머리 기준 1:1, 손 회전은 보정 순간 방향 기준. 시작 트리거로 깨어날 때와 헤드셋 정면 다시 맞춤 때 다시 맞춘다. 시점(8cm)·손목(5cm)은 관 안으로 제한. VR 경로는 Meta XR Simulator(OpenXR 런타임)로 기기 없이 시험할 수 있다(VR_CHECKLIST 참고). 2026-12-09: VR 그립 잡기 판정은 손 보정 뒤 LateUpdate에서 한다(VirtualGrasp가 프레임 앞쪽에 손목을 추적 원본 위치로 옮기기 때문). 머리 기준점은 카메라 시작 위치를 관 안으로 보정한 점, 머리는 기준점에서 몸 범위(0.15/0.15/0.2m)까지, 손은 화면에 보이는 머리 기준. 에디터+Meta XR Simulator에서만 썸스틱·A/B로 손 이동·휘두르기. Play 중 스크립트 재컴파일 금지(VirtualGrasp 강제 종료 위험).
- 연료와 산소는 같은 값이며 게이지는 하나다. 시간에 따라 줄고 라이터를 켜 두면 2배로 줄어, 켜 둔 채 약 2분·끈 채 약 4분이면 바닥난다(2026-12-15, OxygenManager `unlitTimeLimitSeconds` 240·`litDrainMultiplier` 2). 시작점은 "라이터를 켜 둔 채 남은 시간"(FractionForLitSeconds) 기준: 남은 1분 긴장한 숨, 남은 20초(산소 16.7%)부터 시야가 흐려지는 산소 결핍 효과(OxygenDeprivationEffect)·심장 소리·헐떡임·약한 불 소리. 소진 시 암전 → "탈출 실패" 문구 → 6초 뒤 타이틀. 기존 암전 연결(EndHandler)은 깨뜨리지 않는다.
- 코드의 "Oxygen"과 기획의 "연료"는 같은 개념이다. 이름 변경은 내가 승인하기 전까지 하지 않는다.
- 확정된 게임 흐름 (2026-12-07): 시작 → 깨어남(눈 뜨기 연출) → 라이터를 켜서 관 내부에 적힌 도형과 숫자의 관계를 확인 → 얻은 힌트를 조합해 양철통 다이얼 자물쇠 해제 → 떨어진 망치를 쥐고 휘둘러 관을 부숨 → 탈출(끝). 연료(=산소)가 바닥나면 암전으로 실패. 이전 기획의 'P3 덮개 점검'은 이 흐름으로 대체한다.
- 퍼즐 세부값(자물쇠 자릿수, 도형·숫자 배치)은 해당 단계 계획에서 정하고 승인받는다. 단계 순서(2026-12-07 변경): 4 게임 흐름 → 5 망치·관 파괴·탈출(퍼즐 없이 먼저) → 6 단서 → 7 자물쇠 → 8 양철통·망치 등장 연결 → 9 마무리.
- 망치·관 파괴 확정값(2026-12-07, 2026-12-08 완화, 2026-12-16 타격 수 변경): 6회 타격에 파괴(예전 4회), 타격 감도 Normal(뚜껑 아래 12cm 안에서 위쪽 0.8m/s, Soft/Normal/Firm = 0.5/0.8/1.4), 망치질로 연료 추가 소모 없음, 엔딩은 빛 → 흰 화면 → 탈출 문구 → 시작 입력으로 재시작. 망치 겉모양은 OpenGameArt의 CC0 망치 모델(`Assets/_Project/Art/Hammer/`, 텍스처 1024로 축소, Metallic+Glossiness를 `T_Hammer_MetallicSmoothness`로 합침)이며, 잡기·타격 판정은 Hammer의 Handle/Head 상자 Collider와 Head 위치를 쓴다(겉모양만 꺼 둠).
- 쥐기·놓기 확정(2026-12-08, 같은 날 수정): 망치는 수평으로 눕혀 쥐어 머리(때리는 면)가 눈앞(시점 쪽)에 오고 손잡이가 앞으로 뻗으며, 때리는 면은 위(관 뚜껑)를 본다(`holdLevelFaceUp`, `levelHeadTowardViewer`). PC 휘두르기는 머리를 아래로 젖혔다가 위로 쳐올리며, 손이 낮아도 뚜껑까지 팔을 뻗는다. 놓으면 공중에서 눕히지 않고, 손 움직임을 이어받아 그대로 떨어진 뒤 서 있으면 넘어져 눕는다(DropSettle, 라이터·망치 공통). 망치 무게 중심은 머리 쪽.
- 퍼즐 연결 방법(8단계): Hammer의 HammerObjective에서 `Start Available`을 끄고, 자물쇠가 풀릴 때 `HammerObjective.Reveal()`을 호출한다. 안내 문구를 망치를 얻었을 때 띄우려면 `Hint Timing`을 `OnHammerGrabbed`(쥐었을 때) 또는 `OnHammerRevealed`(나타날 때)로 바꾼다.
- 양철통 자물쇠(2026-12-09, 7·8단계를 단서보다 먼저 연결): 양철통은 팀원 브랜치 dustjddl301의 Hanging_RectTinCan(관 가운데에서 머리 쪽 0.2m, 왼쪽 위, 0.88배·몸체 높이 0.6배). 비밀번호 3자리 기본 119(위급 번호, 사용자 승인 전 임시값). VR은 A/X로 번호판을 열고 검지로 ▲▼를 누르며 손을 떼면 닫힘, PC는 B 키로 열고 마우스 클릭(번호판이 열린 동안 커서가 풀림). 맞으면 자물쇠 떨어짐 → 바닥 뚜껑 열림 → HammerObjective.Reveal()로 망치 낙하.
- 도형·숫자 단서(2026-12-10, 6단계): 번호는 판마다 새로 만든다(숫자 1·2·3·4·5·7·8에서 겹치지 않게 3개, 도형 원·세모·네모·별·마름모 중 3개). 짝 그림 "도형 = 숫자" 3장(뚜껑·왼쪽 벽·오른쪽 벽)과 순서 그림 "도형 → 도형 → 도형" 1장(양철통 앞면). 숫자는 켠 라이터 불꽃 0.28m 안에서만 보이고 도형은 어둠에서 희미하게 보인다. 미끼 단서는 필요하면 나중에. VR 번호판은 가슴 앞, 썸스틱 좌우로 자리, A/X ▲·B/Y ▼(손가락 누르기는 기본 끔), 썸스틱 누르기로 닫기. 양철통은 0.62배(약 22×18×23cm), 망치는 통 바로 아래에 숨겼다가 뚜껑이 열리면 떨어짐. 시점은 발쪽을 보는 똑바른 자세라 벽 그림 위쪽은 뚜껑 쪽이다.
- 게임 안 문구는 UiTextSettings(GameFlow)에서 언어를 정한다. 한글 폰트는 나눔고딕 Bold(`Assets/_Project/Fonts/NanumGothic-Bold.ttf`, SIL OFL 1.1)를 연결해 한국어로 표시한다(2026-12-08, 메뉴 8). 문구는 짧게 쓴다: 시작 "트리거를 당겨 시작", 안내 "망치로 관 뚜껑을 쳐서 부수세요", 탈출 "탈출 성공" / "트리거를 당겨 다시 시작".
- 조작 기본값: VR은 그립 한 번=잡기/다시=놓기(토글, 라이터·망치 공통, 한 손에 하나), 라이터를 든 손의 트리거=점화/소화, 망치는 위로 휘둘러 뚜껑 타격, 시작은 타이틀 메뉴(VR: 썸스틱 위아래 고르기·좌우 음량, 트리거 또는 A/X 선택, B/Y 뒤로 / PC: ↑↓ 고르기·←→ 음량·Enter 선택·Backspace 뒤로). 탈출·실패 뒤에는 트리거(PC Enter)로 타이틀로 돌아가며, 실패는 "탈출 실패" 문구 뒤 6초·탈출은 20초 뒤 저절로 돌아간다(2026-12-14 step9, 2026-12-15 step10). 탈출하면 관이 부서지는 소리 뒤 모든 소리를 줄여 "탈출 성공" 문구 동안 조용하다. PC는 좌/우 클릭=잡기/놓기, F=쥔 물체 모두 놓기, Space=점화, 마우스 휠 클릭 또는 F8=쥔 망치 휘두르기(에디터 전용, 가짜 타격이 아니라 실제로 뚜껑까지 휘두름), F7=망치 없이 뚜껑 테스트 타격(에디터 전용), F6=산소 10% 감소(에디터 전용, 산소 결핍 효과 확인). 글자 키는 XR Device Simulator가 대부분 쓰므로(T·R 포함) 개발용 키는 기능 키로 둔다, 시작·재시작은 Enter. 깨어나는 동안 고개·손은 움직이고 라이터만 잠근다. 눈 뜨기 연출은 눈꺼풀+밝기, 약 7초.

## 현재 개발 씬 구성 (2026-12-07, SampleScene_WorldFramePrototype 기준)
- 손 리그는 프로젝트 소유 Variant `Assets/Prefabs/ReplayBaseLinePhysicalHand_Lighter.prefab`(좌우 분리 메시 GleechiHandMesh_LeftHand/RightHand)을 사용한다. 같은 씬의 `ReplayBaseLinePhysicalHand_BURIED` 인스턴스는 비활성이다.
- `Lighter_FBX`에 LighterInteractionController와 LighterController가 있다. PC는 좌/우 클릭 잡기·놓기, F 놓기, Space 점화. VR은 `Assets/Resources/VG_XRI_Actions.inputactions`의 GrabLeft/GrabRight(그립 유지 잡기)와 ToggleLighter(라이터를 든 손의 triggerPressed)를 쓴다.
- 라이터를 잡으면 잡은 손의 분리 메시를 숨긴다(기획: 손 대신 라이터가 쥐어짐). LighterGripPoseController는 아직 연결하지 않았다.
- FadeCanvas는 Screen Space - Camera이며 카메라 참조는 비어 있다. EndHandler가 실행 시 MainCamera에 연결한다. VR 세션에서는 ControllerHandPoseBridge가 카메라 근거리 클립면을 0.03m로 낮춘다.
- 이 구성의 PC·VR 검증 상태는 docs/DEVLOG.md와 docs/VR_CHECKLIST.md를 따른다.

## 이전 SampleScene의 손과 라이터 기록 (2026-11-15, main b6dc6be 저장본 기준, 참고용)
- 이 항목은 이전 활성 씬 Assets/Scenes/SampleScene.unity 기준 기록이다. 저장본에는 XR Origin (VR) > Camera Offset > XR Controller Right 계층이 없다.
- 씬에는 XR Device Simulator와 VirtualGrasp SDK 원본 ReplayBaseLinePhysicalHand 프리팹 인스턴스가 있다. 이 프리팹에는 내부 Origin, Main Camera, AudioListener가 있으며 MyVirtualGrasp는 Replay 모드이고 Primary Sensor Profile은 비어 있다. 따라서 현재 구성을 라이브 XRI 컨트롤러 손 리그로 간주하지 않는다.
- 씬의 해당 인스턴스는 VG 기본 GleechiRig 메시를 사용하고, SkinnedMeshRenderer 재질에는 PolyOne Free VR Hands_M 씬 인스턴스 Override가 있다.
- 저장된 씬에서는 UniversalController와 컨트롤러 자식 Lighter를 확인하지 못했다. Lighter_FBX는 컨트롤러 자식이 아닌 별도 씬 오브젝트이며 원본 모델은 Assets/devotid/Lighter/Models/Lighter_FBX.FBX에 있다.
- 향후 XR Origin/컨트롤러 계층을 추가하더라도 XR Controller 루트는 추적과 입력의 기준일 수 있으므로 삭제하지 않는다. SDK 원본 프리팹은 수정하지 않고 프로젝트 소유 Prefab Variant로 변경한다.

## 팀·브랜치 운영
- 이 저장소의 main이 유일한 개발 기준이다. 게임 코드, 메인 씬(`SampleScene_WorldFramePrototype`), 통합과 PR 병합은 main 담당자(저장소 주인)가 맡는다.
- 팀원은 에셋 제작과 적용 테스트를 맡는다. 작업 방법은 docs/ASSET_PIPELINE.md를 따른다(main에서 `feature/asset-이름` 브랜치, `Assets/_Project/Art/` 안에서 작업, 테스트 씬은 `Assets/_Project/AssetTest/`).
- 원격 `dustjddl301` 브랜치는 10/28 기준 에셋 테스트용 샌드박스다. main에 병합하지 않는다. 필요한 에셋만 .meta와 함께 골라 별도 브랜치로 옮긴다.
- 메인 씬은 main 담당자만 수정한다. 팀원 작업은 프리팹과 에셋 폴더로 한정해 씬 충돌을 막는다.
- AI 도구(Codex, Claude)는 같은 작업을 동시에 하지 않는다. 둘 다 이 문서를 따른다.
- 새 대화 시작 프롬프트, 작업 요청서 형식, 사용자가 직접 할 조작의 안내 형식은 docs/PROMPT_GUIDE.md를 따른다. 화면 조작은 기본으로 하지 않고 "사용자님이 할 일"로 안내한다.

## 작업 원칙
1. 추측하지 말고, 확인되지 않은 것은 "확인 필요"라고 말하고 질문한다.
2. 수정 전에 관련 파일을 읽고 현재 구조를 요약한다.
3. 기획과 충돌하는 제안은 하지 않는다. 불가피하면 이유를 설명하고 승인을 받는다.
4. 변경은 최소 범위로 하고, 수정할 파일과 이유를 먼저 알린다.
5. Library/, Temp/, Packages/, Assets/_Recovery/, 기존 .meta 파일은 요청 없이 수정하지 않는다.
6. 씬/프리팹 YAML 직접 수정은 위험을 먼저 설명하고, 가능하면 에디터 작업 절차(클릭 순서)로 안내한다.
7. 삭제는 "비활성화 → 내 확인 → 삭제" 순서다. 삭제 전에 참조하는 스크립트와 씬 연결을 모두 찾아 보고한다.
8. 설명과 코드 주석은 한국어, 소스 파일은 UTF-8로 유지한다.
9. 수치(속도, 소모율, 시간, 밝기, 파티클 수)는 SerializeField 또는 ScriptableObject로 노출한다.
10. Quest 3S 성능을 고려한다. 실시간 그림자 다수, 과도한 파티클, 고비용 후처리는 피하고, 쓰게 되면 이유를 알린다.

## 진행 방식
각 단계는 "계획 보고 → 내 승인 → 구현 → 검증 방법 보고" 순서이며, 한 번에 한 단계만 한다.
계획 보고에는 (1) 수정/생성/삭제할 파일, (2) 변경 이유와 영향 범위, (3) 내가 에디터에서 할 작업, (4) 완료 기준과 테스트 방법을 담는다.
구현 후 보고는 "바꾼 것 / 확인하지 못한 것 / 내가 에디터에서 할 일"을 구분한다.

## 테스트 환경 규칙
- 개발은 PC에서 하고, VR 기기(Meta Quest 3S)는 대여라 항상 테스트할 수 없다. 모든 기능은 PC에서 최대한 확인 가능하게 만든다.
- 각 단계의 완료 기준을 [PC 확인]과 [VR 확인]으로 나눈다. PC 확인만 끝난 항목은 "VR 검증 필요"로 표시하고 완료됐다고 단정하지 않는다.
- Codex는 VR 기기를 조작할 수 없다. Unity 에디터는 아래 'Unity 에디터 도구 사용 규칙'에 따라 제한적으로만 조작할 수 있다. VR 확인이 필요한 항목과 규칙이 허용하지 않는 에디터 작업은 '내가 할 일'로 안내한다.
- 조정이 필요한 수치(물리, 불꽃, 연료, 밝기)는 Inspector에 노출한다. VR 세션에서 비교할 수 있도록 프리셋(Soft/Normal/Firm 등)과 개발 전용 디버그 표시(연료량 등)를 지원하고, 개발 전용 요소는 Development Build 또는 에디터에서만 활성화한다.
- docs/DEVLOG.md의 각 항목에 [PC 검증 완료] / [VR 검증 필요] / [VR 검증 완료] 태그를 붙인다.
- 각 단계 종료 시 "VR 검증 체크리스트"(확인 항목, 확인 방법, 정상 기준)를 docs/VR_CHECKLIST.md에 추가한다. 대여 세션에서 그대로 따라 할 수 있는 순서로 쓴다.

## Git 규칙
- main에 직접 커밋하지 않는다. 단계마다 main에서 브랜치를 새로 만든다. 이름은 feature/stepN-설명 형식이다.
- 작업 시작 전에 git status와 현재 브랜치를 확인하고 보고한다. 작업 트리가 깨끗하지 않으면 변경 파일 목록을 보고하고, 아래 "알려진 자동 갱신 파일"에 해당하지 않는 변경이 있을 때만 멈추고 알린다.
- 커밋은 작게 나누고, 메시지는 "[stepN] 한 줄 설명" 형식으로 한국어로 쓴다.
- 커밋 전 git status와 diff 요약을 확인한다. Library/, Temp/, Logs/, UserSettings/ 등 생성물이 포함되면 커밋하지 말고 알린다.
- 새로 만든 파일의 .meta 파일은 함께 커밋한다.
- 씬(.unity)/프리팹(.prefab) 변경이 포함된 커밋은 따로 분리하고, 무엇이 바뀌었는지 설명을 붙인다.
- force push, 히스토리 재작성(rebase, reset --hard), 브랜치 삭제, .gitignore 및 LFS 설정 변경은 내 승인 없이 하지 않는다.
- 푸시가 불가능한 환경이면 커밋까지만 하고 그 사실을 알린다.
- 단계가 끝나면 docs/DEVLOG.md에 항목을 추가한다 (날짜, 단계, 한 일, 확인하지 못한 것, 다음 할 일).
- 병합은 내가 GitHub에서 직접 한다. 다음 단계 브랜치는 병합된 최신 main에서 만든다.

## Unity 에디터 도구 사용 규칙
- 이 환경에서 Codex는 Unity Pipeline 패키지(com.unity.pipeline)를 통해 Unity 에디터 명령을 쓸 수 있다.
- 등급 1 (승인 없이 가능): 읽기 전용 조회. 씬 계층, 선택, 오브젝트 필드, 에셋 검색, 프로젝트 설정 조회, 콘솔 로그 읽기, 컴파일 상태와 연결 상태 확인
- 등급 2 (명령마다 내 승인 후): 스크립트 재컴파일, Play 모드 시작과 정지, 입력 시뮬레이션. 실행 전에 무엇을 확인하려는지 말하고, 끝나면 Play 모드를 정지하며, 씬을 저장하지 않는다.
- 등급 3 (기본 금지. 내가 해당 작업을 명시적으로 지시했을 때만): 씬, 오브젝트, 컴포넌트, 프리팹, 에셋의 생성과 편집과 이동과 삭제, 씬 저장, 프로젝트 설정 변경, 패키지 변경. 지시받아도 실행 전에 정확한 대상과 변경 내용을 보고하고 한 번 더 확인받는다.
- 등급 4 (금지): C# 코드를 실행하는 eval 계열 명령, Player 빌드(Build_Prj 등 Git 추적 폴더를 바꿀 수 있음)
- 등급 1(읽기 전용)은 작업 트리 상태와 무관하게 실행할 수 있다. 등급 2 이상은 실행 전에 git status를 기준선으로 기록하고, 알려진 자동 갱신 파일 외의 변경이 있으면 멈추고, 실행 후 git status로 바뀐 파일을 보고한다. 예상하지 못한 변경이 생기면 즉시 멈추고 알린다.
- 내가 에디터에서 직접 작업 중일 때는 등급 2 이상의 명령을 실행하지 않는다.
- 기존 규칙 "씬/프리팹 YAML 직접 수정 금지"는 그대로 유지한다.

## 알려진 자동 갱신 파일
(예외) Quest·XR 설정을 의도적으로 바꾼 경우(예: `BURIED > Quest 빌드 설정` 메뉴 실행, XR Plug-in Management 수동 변경)에는 아래 OpenXRPackageSettings.asset의 변경 내용을 확인한 뒤 해당 작업 커밋에 포함한다. 바꾸지 않았는데 바뀐 경우에만 아래 규칙을 따른다.
Unity 에디터가 열려 있거나 열릴 때 스스로 다시 쓰는 파일이다. 변경 여부를 점검할 때 "내가 만든 변경"으로 보지 않는다.
- Assets/XR/Settings/OpenXRPackageSettings.asset
- ProjectSettings/Packages/com.unity.learn.iet-framework/Settings.json
- ProjectSettings/Packages/com.unity.probuilder/Settings.json
규칙:
- 위 파일은 내가 요청하지 않는 한 되돌리거나(git restore) 커밋하거나 편집하지 않는다. 커밋할 때는 파일 이름을 명시해서 추가하고, git add -A와 git commit -a는 쓰지 않는다.
- Unity 명령을 실행하기 전에 git status --short를 기준선으로 기록하고, 실행 후 다시 찍어 기준선과 비교한다. 기준선에 없던 새 변경이나 위 목록 밖의 변경이 생기면 멈추고 알린다.
- 읽기 전용 Unity 조회(상태, 계층, 콘솔 읽기)는 작업 트리 상태와 무관하게 실행할 수 있다.
- 이 목록에 파일을 추가하는 것은 내가 승인한 뒤에만 한다.
