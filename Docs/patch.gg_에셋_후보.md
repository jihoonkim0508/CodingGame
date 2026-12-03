# patch.gg 에셋 후보

## 효과음

미리 듣기 영상(MP4): [Report/2026-11-29/2026-11-29_patch.gg 에셋 추천/효과음/](<../Report/2026-11-29/2026-11-29_patch.gg 에셋 추천/효과음/>)
- 번호가 붙은 소리는 take 2~3개를, ID가 둘인 소리는 둘 다 이어서 들려줍니다.

비어 있거나 약한 효과음을 채울 후보입니다.
- 모두 Kenney 팩이고, CC0이라 크레딧이 필요 없습니다.
- 파일은 OGG이고 하나에 0.01~0.2MB입니다.
- 번호가 붙은 소리는 같은 이름으로 여러 버전(take)이 있습니다.
- patch.gg의 실제 ID와 주소에는 끝에 `.ogg`가 붙습니다(예: `kenney:impact-sounds/impactMetal_heavy_000.ogg`).

| 용도 | 에셋 ID | 팩 | 판단 |
|:-:|:-:|:-:|:-:|
| 가드 깨짐 | `kenney:impact-sounds/impactMetal_heavy_000` | Impact Sounds | 좋음 |
| 가드 깨짐 (다른 결) | `kenney:impact-sounds/impactPlate_heavy_000` | Impact Sounds | 좋음 |
| 공격 타격 | `kenney:impact-sounds/impactPunch_medium_000` | Impact Sounds | 좋음 |
| 로봇 파괴 | `kenney:sci-fi-sounds/explosionCrunch_000` | Sci-fi Sounds | 좋음 |
| 로봇 파괴 (낮은 폭발) | `kenney:sci-fi-sounds/lowFrequency_explosion_000` | Sci-fi Sounds | 좋음 |
| 가드·실드 | `kenney:sci-fi-sounds/forceField_000` | Sci-fi Sounds | 좋음 |
| 원거리 사격 | `kenney:sci-fi-sounds/laserSmall_000` | Sci-fi Sounds | 좋음 |
| 큰 사격 | `kenney:sci-fi-sounds/laserLarge_000` | Sci-fi Sounds | 좋음 |
| 보스 등장 | `kenney:sci-fi-sounds/spaceEngineLarge_000` | Sci-fi Sounds | 좋음 |
| UI 클릭 | `kenney:interface-sounds/click_001` | Interface Sounds | 좋음 |
| UI 선택·토글 | `kenney:interface-sounds/select_001`, `toggle_001` | Interface Sounds | 좋음 |
| 확인 | `kenney:interface-sounds/confirmation_001` | Interface Sounds | 좋음 |
| 오류 (코드 편집기) | `kenney:interface-sounds/error_001` | Interface Sounds | 좋음 |
| 창 열기·닫기 | `kenney:interface-sounds/open_001`, `close_001` | Interface Sounds | 좋음 |
| 회복·버프 | `kenney:digital-audio/powerUp10` | Digital Audio | 좋음 |
| 감속 | `kenney:digital-audio/phaserDown1` | Digital Audio | 좋음 |
| 전기 공격 | `kenney:digital-audio/zap1` | Digital Audio | 좋음 |
| 웨이브 시작 | `kenney:digital-audio/threeTone1` | Digital Audio | 좋음 |
| 코인 획득 | `kenney:digital-audio/pepSound1`, `highUp` | Digital Audio | 검토 |
| 코인·보상 | `kenney:rpg-audio/handleCoins` | RPG Audio | 검토 |
| 승리·패배 짧은 음악 | `kenney:music-jingles/jingles_PIZZI00` | Music Jingles | 좋음 |

- **Music Jingles**는 8-bit, hit, 피치카토, 색소폰, 스틸드럼 다섯 가지 스타일에 스타일마다 17개씩 있습니다. 길이는 1~2초입니다. 장난감 느낌에는 피치카토(`PIZZI`)와 스틸드럼이 가장 잘 맞습니다.
- **코인 소리**는 `handleCoins`가 동전 짤랑 소리라서, 밝은 "띵" 소리를 원하면 Digital Audio 쪽이 낫습니다.
- **라이브러리에 없는 것:** 경보 사이렌, 얼음·빙결, 회복 차임. WAV 파일도 없습니다.

## 배경음악

미리 듣기 영상(MP4, 곡 전체): [Report/2026-11-29/2026-11-29_patch.gg 에셋 추천/배경음악/](<../Report/2026-11-29/2026-11-29_patch.gg 에셋 추천/배경음악/>)

| 용도 | 곡 | 에셋 ID | 라이선스 | 길이(초) | 크기(MB) | 반복 | 판단 |
|:-:|:-:|:-:|:-:|--:|--:|:-:|:-:|
| 맵·전투 | Stage 1 (Juhani Junkala) | `opengameart:4-chiptunes-adventure/juhani_junkala_chiptune_adventures_1_stage_1` | CC0 | 41 | 1.68 | 끊김 없이 반복 | 좋음 |
| 전투 | Funk Game Loop (Kevin MacLeod) | `incompetech:funk_game_loop` | CC BY | 57 | 1.06 | 반복용 | 좋음 |
| 타이틀 | Monkeys Spinning Monkeys (Kevin MacLeod) | `incompetech:monkeys_spinning_monkeys` | CC BY | 125 | 2.24 | 반복 가능 | 좋음 |
| 타이틀·맵 | Poor, but happy (HoliznaCC0) | `opengameart:happy-lo-fi-lofi-collection/01_holiznacc0_poor_but_happy` | CC0 | 128 | 4.00 | 표시 없음 | 검토 |
| 보스 웨이브 | Epic boss battle (Juhani Junkala) | `opengameart:boss-battle-music/juhani_junkala_epic_boss_battle_seamlessly_looping` | CC0 | 123 | 2.50 | 끊김 없이 반복 | 검토 |

- **곡별 메모**
  - Funk Game Loop는 104 BPM의 통통 튀는 곡입니다.
  - Monkeys Spinning Monkeys는 144 BPM의 피치카토 곡입니다.
  - Epic boss battle은 장난스럽다기보다 웅장합니다.
- **같은 분위기의 대안:** `incompetech:wah_game_loop`, `incompetech:slow_ska_game_loop`, `incompetech:cheery_monday`
- **크레딧:** CC BY 곡은 크레딧에 "Kevin MacLeod (incompetech.com)"를 넣어야 합니다.
- **라이브러리 현황:** 음악 1,812곡 중 1,443곡이 Kevin MacLeod 곡입니다. CC0은 약 37곡, 반복용으로 표시된 곡은 128곡뿐입니다.

## VFX·셰이더

미리보기 그림: [Report/2026-11-29/2026-11-29_patch.gg 에셋 추천/VFX·셰이더/](<../Report/2026-11-29/2026-11-29_patch.gg 에셋 추천/VFX·셰이더/>)

| 용도 | 에셋 ID | 출처 | 라이선스 | 형식 | 판단 |
|:-:|:-:|:-:|:-:|:-:|:-:|
| 가드 효과 | `cc0shaders:energy-shield-001` | CC0 Shaders (Daniel Ilett) | CC0 | Unity 6.1·Shader Graph zip | 좋음 |
| 로봇·몬스터 파괴 | `cc0shaders:perlin-dissolve-001` | CC0 Shaders | CC0 | Unity 6.1·Shader Graph zip | 좋음 |
| 로봇·몬스터 파괴 (다른 무늬) | `cc0shaders:voronoi-dissolve-001` | CC0 Shaders | CC0 | Unity 6.1·Shader Graph zip | 좋음 |
| 배치 미리보기·유령 로봇 | `cc0shaders:basic-hologram-001` | CC0 Shaders | CC0 | Unity 6.1·Shader Graph zip | 좋음 |
| 선택 외곽선 | `cc0shaders:hull-outline-001` | CC0 Shaders | CC0 | Unity 6.1·Shader Graph zip | 좋음 |
| 카메라를 가리는 소품 흐리게 | `cc0shaders:dither-transparency-001` | CC0 Shaders | CC0 | Unity 6.1·Shader Graph zip | 좋음 |
| 타격·스파크·빛 | `kenney:particle-pack/spark_01` | Kenney Particle Pack | CC0 | PNG | 좋음 |
| 파괴·보스 등장 연기 | `kenney:smoke-particles/blackSmoke00` | Kenney Smoke Particles | CC0 | PNG | 검토 |

- **CC0 Shaders:** 텍스처 없이 셰이더만으로 동작합니다. URP에 바로 맞습니다.
- **Particle Pack:** 512px 흑백 PNG 약 80장입니다(스파크, 플레어, 별, 원, 마법, 빛, 연기). 파티클 시스템에서 시안이나 따뜻한 색을 입혀 씁니다.
- **Smoke Particles:** 약 77장입니다. 폭발 프레임이 조금 회화풍이라 우리 스타일과 맞는지 봐야 합니다.
- **Effects 탭:** three.js 웹 데모라 Unity에서는 쓸 수 없습니다.
- Kenney 파티클 두 개는 patch.gg의 실제 ID와 주소에 끝에 `.png`가 붙습니다(예: `kenney:particle-pack/spark_01.png`).

## 맵 소품

미리보기 그림: [Report/2026-11-29/2026-11-29_patch.gg 에셋 추천/맵 소품/](<../Report/2026-11-29/2026-11-29_patch.gg 에셋 추천/맵 소품/>)

책상 작업실 맵과 다음 스테이지 테마에 쓸 소품입니다.

| 소품 | 에셋 ID | 출처 | 라이선스 | 트라이앵글 | 판단 |
|:-:|:-:|:-:|:-:|--:|:-:|
| 머그 | `polyfork:office-mug-8afee0` | Polyfork | CC BY | 400~800 | 좋음 |
| 키보드 | `polyfork:desk-keyboard-6cd4d9` | Polyfork | CC BY | 400~800 | 좋음 |
| 선인장 화분 | `polyfork:potted-cactus-855c1d` | Polyfork | CC BY | 181 | 좋음 |
| 공책 더미 | `polyfork:exercise-book-stack-266d9d` | Polyfork | CC BY | 448 | 좋음 |
| 종이 더미 | `polyfork:paper-stack-713359` | Polyfork | CC BY | 466 | 좋음 |
| 연필 | `polyfork:graphite-pencil-041893` | Polyfork | CC BY | 608 | 좋음 |
| 노트북 | `polyfork:laptop-e775ba` | Polyfork | CC BY | 626 | 좋음 |
| 포스트잇 | `polyfork:sticky-note-patch-009df5` | Polyfork | CC BY | 140 | 좋음 |
| 선인장 (53개 세트) | `kaykit:furniture/cactus_medium_A.gltf` | KayKit Furniture | CC0 | 200~450 | 좋음 |
| 책 세트 | `kaykit:furniture/book_set.gltf` | KayKit Furniture | CC0 | 200~450 | 좋음 |
| 책·모니터·키보드·화분 (140개 세트) | `kenney:furniture-kit/books.glb` | Kenney Furniture Kit | CC0 | 30~160 | 검토 |
| 숲 스테이지 나무 (105개 세트) | `kaykit:forest/Tree_1_A_Color1.gltf` | KayKit Forest | CC0 | 530 | 좋음 |
| 이끼 덮인 그루터기 | `polyfork:moss-covered-stump-7253ab` | Polyfork | CC BY | | 검토 |
| 빛나는 버섯 | `polyfork:glowing-bonnet-mushroom-13f518` | Polyfork | CC BY | | 검토 |

- **Polyfork 사무실 세트:** 파스텔 로우폴리라 지금 책상 맵과 가장 비슷합니다. 위 목록 말고도 마우스, 벽시계, 모니터 암, 케이블 뭉치, 화이트보드, 복합기가 있습니다. 사이트에서 "office"로 검색하고 출처를 Polyfork로 거르면 나옵니다.
  - 텍스처 없이 버텍스 컬러로 칠해져 있고, 파일 하나가 0.1MB 미만입니다.
- **KayKit Furniture:** Polyfork 대신 CC0로 쓸 수 있는 세트입니다. 파스텔 책과 둥근 선인장이 있고, 텍스처는 1024px입니다.
- **Kenney Furniture Kit:** 우리 소품보다 단순하고 각져 있습니다.
- **KayKit Forest:** 둥근 장난감 같은 나무입니다. 파일 하나가 약 0.07MB입니다.

## 캐릭터·몬스터

미리보기 그림: [Report/2026-11-29/2026-11-29_patch.gg 에셋 추천/캐릭터·몬스터/](<../Report/2026-11-29/2026-11-29_patch.gg 에셋 추천/캐릭터·몬스터/>)

| 용도 | 에셋 ID | 출처 | 라이선스 | 트라이앵글 | 리깅·애니메이션 | 판단 |
|:-:|:-:|:-:|:-:|--:|:-:|:-:|
| 새 로봇 유형 (비행 드론) | `polyfork:companion-drone-1d073f` | Polyfork | CC BY | 676 | 애니메이션 1개 | 좋음 |
| 새 로봇 유형 (서비스 드론) | `polyfork:service-drone-bot-3817e5` | Polyfork | CC BY | 602 | 없음 | 좋음 |
| 지네형 줄 서는 적 | `polyfork:stone-centipede-base` | Polyfork | CC BY | 2,808 | 관절 80, 애니메이션 2개 | 검토 |
| 지네형 줄 서는 적 (노래기) | `polyfork:arthropleura-giant-millipede-7ade0b` | Polyfork | CC BY | 3,454 | 관절 132, 애니메이션 2개 | 검토 |
| 벌레형 보행 적 (개미) | `polyfork:wood-ant-base` | Polyfork | CC BY | 2,300~2,800 | 애니메이션 3개 | 검토 |
| 벌레형 보행 적 (사슴벌레) | `polyfork:stag-beetle-base` | Polyfork | CC BY | 2,300~2,800 | 애니메이션 3개 | 검토 |
| 벌레형 보행 적 (외계 벌레) | `polyfork:alien-hive-bug-base` | Polyfork | CC BY | 2,300~2,800 | 애니메이션 3개 | 검토 |
| 비행 적·스폰 표시·포탑 부품 | `kenney:tower-defense-kit/enemy-ufo-a.glb` | Kenney Tower Defense Kit | CC0 | 260 | 없음 | 좋음 |
| 포탑 부품 | `kenney:tower-defense-kit/weapon-ballista.glb` | Kenney Tower Defense Kit | CC0 | 310 | 없음 | 검토 |
| 흰색 포탑 | `scenario:asset_8UTNjGqPSVxf9Y4dbqRNBHdR` | Scenario (AI 생성) | CC BY | 19,000 | 없음 | 검토 |
| 서빙 로봇 | `scenario:asset_fZoeo3fgRcF7dE2coxBCqYTV` | Scenario (AI 생성) | CC BY | 5,000 | 없음 | 검토 |
| 둥근 민트 로봇 | `scenario:asset_a1xoFBX1jBCx9jwwDtHY771b` | Scenario (AI 생성) | CC BY | 30,000 | 없음 | 검토 |

- **Polyfork 드론:** 흰색에 파랑 포인트라 지금 로봇들과 잘 어울립니다.
- **Polyfork 벌레**
  - 형태와 리깅은 좋습니다. 지네는 파일 하나가 5.5MB입니다.
  - 다만 갈색 실제 곤충이라 그대로 쓰면 안 됩니다. 몬스터 디자인 원칙(흰색 + 따뜻한 포인트 하나, 작게 봐도 읽힘, 징그럽지 않게)에 맞게 다시 칠하고 패널 디테일을 더해야 합니다.
- **Kenney Tower Defense Kit:** 160개 세트입니다(UFO 적, 포탑, 대포, 스폰 패드, 크리스탈). 스타일은 맞지만 지형 타일은 잔디라서 쓰지 않습니다.
- **Scenario 로봇:** 흰색+포인트 색은 맞지만, 무겁고 리깅이 없고 AI 생성입니다. 파일은 각각 1.9MB, 1MB, 9.6MB입니다.
- **없는 것:** 나무 괴물이나 트리언트 모델은 라이브러리에 없습니다.

## UI

미리보기 그림: [Report/2026-11-29/2026-11-29_patch.gg 에셋 추천/UI/](<../Report/2026-11-29/2026-11-29_patch.gg 에셋 추천/UI/>)

| 용도 | 에셋 ID | 출처 | 라이선스 | 판단 |
|:-:|:-:|:-:|:-:|:-:|
| 둥근 버튼, 별, 체크박스, 슬라이더 | `kenney:ui-pack/blue-button_rectangle_gradient.png` | Kenney UI Pack | CC0 | 좋음 |
| 톱니, 일시정지, 홈, 트로피, 소리 켬/끔, 과녁, 렌치, 화살표 아이콘 | `kenney:game-icons/gear.png` | Kenney Game Icons | CC0 | 좋음 |
| 자물쇠 등 보드게임 아이콘 | `kenney:board-game-icons/lock_closed.png` | Kenney Board Game Icons | CC0 | 좋음 |

- 둥근 카툰 버튼이라 종이 카드 UI와 잘 맞습니다.
- 아이콘은 흰색 투명 PNG라 색을 입혀 쓸 수 있습니다.
- 픽셀아트 스프라이트(약 7천 장)는 스타일이 맞지 않습니다.

## 머티리얼

미리보기 그림: [Report/2026-11-29/2026-11-29_patch.gg 에셋 추천/머티리얼/](<../Report/2026-11-29/2026-11-29_patch.gg 에셋 추천/머티리얼/>)

| 용도 | 에셋 ID | 출처 | 라이선스 | 해상도(px) | 판단 |
|:-:|:-:|:-:|:-:|--:|:-:|
| 책상 나무결 | `polyhaven:wood_table_001` | Poly Haven | CC0 | 1024 | 검토 |
| 코르크 보드 | `ambientcg:Cork001` | ambientCG | CC0 | | 검토 |
| 종이 | `ambientcg:Paper001` | ambientCG | CC0 | | 검토 |

- 라이브러리의 머티리얼(2,906개)은 모두 실사 PBR 텍스처 세트(1024~2112px)입니다. 스타일라이즈드 머티리얼은 없습니다.
- 은은한 책상 나무결이나 코르크 보드 정도로만 쓸 만합니다. `wood_table_001`은 1.15MB입니다.
- HDRI도 모두 1024px 사진이라 맞지 않습니다.

## 맞지 않는 것

| 분류 | 이유 |
|:-:|:-:|
| Amazon Berkeley Objects (제품 스캔 7,498개) | 실사 |
| SimReady (2,382개) | 실사 |
| Poly Haven 모델 | 실사 |
| Patch 자체 모델 (사람, AI 동물, 기사) | 실사이거나 59,000 트라이앵글·4K 텍스처로 무거움 |
| Scenario AI 모델 대부분 | 100~200만 트라이앵글, 50~90MB |
| HDRI (1,432개) | 1024px 사진 |
| 스플랫 (23개) | URP에서 바로 지원하지 않음 |
| Kenney 픽셀아트 스프라이트 (약 7천 장) | 스타일이 다름 |
| 보이스 팩 | 우리는 디버 목소리를 따로 씀 |
| Effects 탭 | three.js 웹 데모라 Unity에서 못 씀 |
| 머티리얼 대부분 | 실사 PBR |

## 개요·가져오기 전 확인

### patch.gg 라이브러리

| 종류 | 개수 |
|:-:|--:|
| 스프라이트 | 30,686 |
| 3D 모델 | 21,468 |
| 머티리얼 | 2,906 |
| 음악 | 1,812 |
| HDRI | 1,432 |
| 효과음 | 659 |
| 스플랫 | 23 |
| 셰이더 | 8 |
| 합계 | 58,994 |

| 출처 | 개수 |
|:-:|--:|
| Kenney | 36,003 |
| Amazon Berkeley Objects | 7,498 |
| Polyfork | 3,070 |
| ambientCG | 2,637 |
| Poly Haven | 2,383 |
| SimReady | 2,382 |
| KayKit | 1,890 |
| incompetech (Kevin MacLeod) | 1,443 |
| Scenario (AI 생성) | 1,059 |
| Patch | 337 |
| OpenGameArt | 284 |
| CC0 Shaders | 8 |

- 원래 있던 무료 팩을 2026-10월에 한꺼번에 가져온 것으로 보입니다. 새로 만든 그림은 아닙니다.
- 라이선스는 둘뿐이고, 둘 다 상업 작품과 학생 작품에 쓸 수 있습니다.
  - CC0: 43,457개, 크레딧이 필요 없습니다.
  - CC BY 4.0: 15,537개, 크레딧이 필요합니다.
- 에셋 페이지마다 라이선스, 크레딧 문구, 근거 링크가 있습니다.
- 에셋 주소는 `https://patch.gg/create/toolbox/assets/<에셋 ID>` 형식입니다. 목록의 ID를 사이트 검색창에 넣어도 찾을 수 있습니다.
- 검색 필터:
  - 라이선스, 출처, 스타일(실사·스타일라이즈드·로우폴리·픽셀)
  - 모델은 트라이앵글 수, 리깅 여부
  - 음악은 분위기, BPM, 반복용 여부

### 가져오기 전 확인

- **모델 형식:** 3D 모델은 GLB/glTF만 있고 FBX는 없습니다. Unity 6에서는 glTFast 패키지를 깔거나 Blender로 FBX로 바꿔야 합니다.
- **Polyfork 모델의 색:** 텍스처 없이 버텍스 컬러로 칠해져 있습니다. 일반 URP Lit 머티리얼로는 색이 안 나오므로 버텍스 컬러를 쓰는 셰이더가 필요합니다.
- **크레딧:** CC BY 에셋은 사이트가 주는 크레딧 문구를 게임 크레딧 화면에 넣어야 합니다.
  - Polyfork
  - Kevin MacLeod (incompetech.com)
  - Scenario
- **AI 생성 에셋:** Scenario 에셋은 AI가 만든 것입니다. 캡스톤에서는 출처를 밝혀야 할 수 있습니다.
- **원본 팩:** kenney.nl, KayKit, Polyfork, incompetech에서 팩째 받는 편이 낫습니다. patch.gg는 고를 때만 쓰면 됩니다.
- **patch.gg CLI·MCP:** 필요 없습니다. 원클릭 설치 스크립트(`install.ps1`)는 Claude Code, Codex, Cursor의 MCP 설정까지 바꿉니다. 로그인 없이 검색만 하려면 `npx @patchgg/cli assets search`를 쓰면 됩니다.
- **검증하지 않은 것:**
  - 소리는 들어보지 않았습니다. 제목, 태그, 음량으로 고른 것이라 가져오기 전에 꼭 들어봐야 합니다.
  - 모델은 썸네일로만 판단했고, Unity로 가져와 보지 않았습니다.
