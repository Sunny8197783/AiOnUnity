# 직접 조작 장면의 사실 목록 (ho_)

작성 2026-12-03. 소화기, 라디오, 자동심장충격기, 가스 밸브, 분전반을 손으로 다루는 장면을 위해 새로 확인해 더한 안전 문장 35개입니다. 예전부터 있던 사실(`facts.json`과 `facts-ext.json`의 `ext_gauge_bad`, `cpr_*`, `fire_*` 등)도 지금처럼 그대로 쓸 수 있습니다.
문장은 `Assets/_AiOn/Data/Source/facts-ext.json`에 있고(이 표는 그 파일에서 뽑았습니다), id 목록은 `Assets/_AiOn/Scripts/Game/FactsHandsOn.cs`, 검사는 `Assets/_AiOn/Tests/EditMode/HandsOnFactsTests.cs`입니다.

규칙은 하나입니다. **공식처럼 들리는 문장은 이 표의 문장이나 `facts.json`·`facts-ext.json`에 이미 있는 사실만 씁니다.** 그 밖의 문장을 공식 안내처럼 보여 주지 않습니다. 조작 안내("핀을 끝까지 당기세요" 같은 게임 조작 설명)는 자유롭게 쓰되, 아래 "공식 자료가 말하지 않는 것"을 규칙이나 정답처럼 보여 주지 않습니다.

## 코드에서 읽는 법

- `facts.Cite(FactsHandsOn.ExtPinLever)` : 문장(`Text`), `발행처 · 제목`(`Source`), 링크(`Url`). 없는 id는 null.
- `facts.Text(id)` : 문장만. `facts.Source(facts.SourceId(id)).CheckedAt` : 확인일.
- `EasyKorean.FactText(facts, id)` : 쉬운 한국어 모드가 켜져 있으면 쉬운 말 문장, 아니면 확인된 문장. 화면에는 이것을 씁니다.
- 묶음: `FactsHandsOn.Extinguisher`, `Radio`, `Aed`, `Utilities`, `All`. `facts`는 `GameSession.FactsData`(이야기 코드에서는 `ctx.Facts`)입니다.
- 조작 화면(`HandsOnScreen`)의 사실 줄은 문장과 `발행처 · 제목`만 보여 줍니다. 링크와 확인일은 메뉴의 출처 목록에 나옵니다.
- id는 `FactsHandsOn`의 상수로 씁니다. 문자열로 직접 적어도 되지만, 스크립트 안의 `"ho_..."` 문자열이 이 표에 없는 id면 `HandsOnFactsTests`가 실패합니다(오타가 나면 화면에 사실 줄이 조용히 사라지기 때문입니다).

## 어디에 보여 줄지

- 2026-12-03 현재 장면이 실제로 읽는 id는 소화기 작업대의 9개입니다(`ExtinguisherBenchLogic`: gauge, life, seal, pin_lever, pin_free, pin_body, pin_force, sweep, release). `ho_ext_stand`, `ho_ext_small`과 라디오·자동심장충격기·가스·분전반·조명의 24개는 데이터만 있고, 해당 작업대가 만들어지면 읽습니다.
- `ho_ext_pin_force`는 사용자 안내가 아니라 제품 기준이고 문장이 깁니다. 실수 바로 뒤의 한 줄 피드백에는 `ho_ext_pin_free`나 `ho_ext_pin_body`가 맞고, 이 문장은 "핀이 왜 빡빡한가" 같은 선택 설명이나 마무리 요약에 둡니다.
- `ho_aed_pads`는 붙이는 자리를 말로만 설명합니다. 자동심장충격기 작업대는 문장 옆에 패드 그림을 함께 보여 줍니다.
- 쉬운 한국어 문장은 화면 글자와 읽어 주는 음성이 같아야 합니다. 문장을 다른 말과 이어 붙여 읽을 때는 붙이기 전에 각각 `EasyKorean.Of`를 거칩니다.

## 소화기

| id | 문장 | 발행처 | 링크 | 확인일 |
|---|---|---|---|---|
| `ho_ext_pin_lever` | 손잡이(레버)를 누른 상태에서는 안전핀이 잘 빠지지 않습니다. | 대구소방안전본부 | [소방상식 › 소방시설 사용요령 › 소화기](https://www.daegu.go.kr/119/index.do?menu_id=00001575) | 2026-12-03 |
| `ho_ext_pin_free` | 안전핀은 손잡이를 잡지 않은 상태에서 뽑아야 합니다. | 소방청 119안전신고센터 | [정보마당 › 소소심 캠페인(소화기 사용방법)](https://www.119.go.kr/Center119/sense03.do) | 2026-12-03 |
| `ho_ext_pin_body` | 소화기 몸통을 단단히 잡고 안전핀을 뽑습니다. | 대한민국 정책브리핑(소방청) | [아파트 화재 시 국민행동요령에 대해 알려드립니다(2024.1.24, 카드/한컷)](https://www.korea.kr/multi/visualNewsView.do?newsId=148925135) | 2026-12-03 |
| `ho_ext_seal` | 손잡이 부분의 봉인 줄을 제거한 뒤 안전핀을 뽑습니다. | 소방청 119안전신고센터 | [정보마당 › 소소심 캠페인(소화기 사용방법)](https://www.119.go.kr/Center119/sense03.do) | 2026-12-03 |
| `ho_ext_pin_force` | 기술기준상 소화기 안전장치는 작동 중 자동으로 풀리는 구조이거나 하나의 동작으로 쉽게 풀리는 구조여야 하며, 안전장치를 푸는 데 필요한 힘은 20 N 이상 70 N 이하여야 합니다. | 국가법령정보센터 | [소화기의 형식승인 및 제품검사의 기술기준 제22조(소방청 고시)](https://www.law.go.kr/%ED%96%89%EC%A0%95%EA%B7%9C%EC%B9%99/%EC%86%8C%ED%99%94%EA%B8%B0%EC%9D%98%ED%98%95%EC%8B%9D%EC%8A%B9%EC%9D%B8%EB%B0%8F%EC%A0%9C%ED%92%88%EA%B2%80%EC%82%AC%EC%9D%98%EA%B8%B0%EC%88%A0%EA%B8%B0%EC%A4%80) | 2026-12-03 |
| `ho_ext_stand` | 실외에서는 바람을 등지고, 실내에서는 탈출할 문을 등지고 서서 호스를 불 쪽으로 향합니다. | 소방청 | [소방안전교육 교재(어르신용, PDF)](https://119metaverse.nfa.go.kr/upload/safety/IGItl020Nj1.%20%5B%EC%86%8C%EB%B0%A9%EC%B2%AD%5D%20%EC%86%8C%EB%B0%A9%EC%95%88%EC%A0%84%EA%B5%90%EC%9C%A1_%EC%96%B4%EB%A5%B4%EC%8B%A0%EC%9A%A9(190x260).pdf) | 2026-12-03 |
| `ho_ext_sweep` | 노즐을 빼서 잡고 불 쪽으로 향한 뒤, 가까이 접근해 손잡이를 힘껏 움켜쥐고 빗자루로 쓸 듯이 골고루 쏩니다. | 국민재난안전포털(행정안전부) | [국민행동요령 › 소화기 사용법](http://mepv2.safekorea.go.kr/safety_guide/safeGuide/showDetail_02011_01.html) (http만 제공) | 2026-12-03 |
| `ho_ext_release` | 대구소방안전본부 안내: 불의 아래쪽에서 비로 쓸 듯이 덮어 나가고, 불이 꺼지면 손잡이를 놓습니다. 손잡이를 놓으면 약제 방출이 멈춥니다. | 대구소방안전본부 | [소방상식 › 소방시설 사용요령 › 소화기](https://www.daegu.go.kr/119/index.do?menu_id=00001575) | 2026-12-03 |
| `ho_ext_gauge` | 소화기 압력계 바늘이 녹색 구간에 있어야 정상입니다. | 대한민국 정책브리핑(소방청) | [소화기 수명이 최대 10년?(2019.10.22)](https://www.korea.kr/news/cardnewsView.do?newsId=148865819) | 2026-12-03 |
| `ho_ext_life` | 소화기 내용연수는 10년이며, 한국소방산업기술원의 성능확인 검사를 통해 1회에 한하여 3년 연장 사용할 수 있습니다. | 대한민국 정책브리핑(소방청) | [소화기 수명이 최대 10년?(2019.10.22)](https://www.korea.kr/news/cardnewsView.do?newsId=148865819) | 2026-12-03 |
| `ho_ext_small` | 불길이 천장까지 닿지 않은 작은 불이라면 소화기나 물양동이 등으로 신속히 끄고, 불길이 커져서 대피해야 할 경우에는 계단을 통해 밖으로 대피합니다. | 대한민국 정책브리핑(소방청) | [아파트 화재 시 국민행동요령에 대해 알려드립니다(2024.1.24, 카드/한컷)](https://www.korea.kr/multi/visualNewsView.do?newsId=148925135) | 2026-12-03 |

## 휴대 라디오

| id | 문장 | 발행처 | 링크 | 확인일 |
|---|---|---|---|---|
| `ho_radio_listen` | 경계경보가 발령되면 즉시 TV·라디오 방송을 들으며 정부 안내에 따라야 합니다. | 국민안전24 | [비상대비 행동요령(경계경보 때 방송 듣기, 생존배낭, 대피소)](https://www.safekorea.go.kr/safekorea-kor/acts/nacts/action-guide.do?&category=stateOfEmergency&actsHeaderTitle=%EB%B9%84%EC%83%81%EB%8C%80%EB%B9%84&menuSn=4) | 2026-12-03 |
| `ho_radio_batteries` | 생존배낭에 라디오를 넣고, 정부 안내 방송을 듣기 위해 라디오 건전지는 여분을 충분히 준비해 둡니다. | 국민안전24 | [비상대비 행동요령(경계경보 때 방송 듣기, 생존배낭, 대피소)](https://www.safekorea.go.kr/safekorea-kor/acts/nacts/action-guide.do?&category=stateOfEmergency&actsHeaderTitle=%EB%B9%84%EC%83%81%EB%8C%80%EB%B9%84&menuSn=4) | 2026-12-03 |
| `ho_radio_shelter` | 대피소에서는 TV와 라디오로 정부 안내방송에 귀 기울이고, SNS로 퍼지는 유언비어에 주의합니다. | 국민안전24 | [비상대비 행동요령(경계경보 때 방송 듣기, 생존배낭, 대피소)](https://www.safekorea.go.kr/safekorea-kor/acts/nacts/action-guide.do?&category=stateOfEmergency&actsHeaderTitle=%EB%B9%84%EC%83%81%EB%8C%80%EB%B9%84&menuSn=4) | 2026-12-03 |
| `ho_radio_blackout` | 불시 정전에 대비해 가정에 손전등, 비상 식음료, 휴대용 라디오를 미리 준비해 둡니다. | 국민안전24 | [정전·전력부족 행동요령(불시 정전 대비 준비물)](https://www.safekorea.go.kr/safekorea-kor/acts/nacts/action-guide.do?&category=powerOutagesandShortages&actsHeaderTitle=%EC%A0%95%EC%A0%84%20%EB%B0%8F%20%EC%A0%84%EB%A0%A5%EB%B6%80%EC%A1%B1&menuSn=4) | 2026-12-03 |
| `ho_radio_signals` | 라디오에서 경계경보는 음성방송으로, 공습경보는 사이렌과 음성방송으로 전달됩니다. | 국민안전24 | [민방위 경보(공중파 라디오 경보 신호 방법)](https://www.safekorea.go.kr/safekorea-kor/edtr/clns/cdal/civilDefenseAlarm.do?menuSn=57) | 2026-12-03 |
| `ho_radio_fm` | FM 방송은 88~108MHz 대역을 사용합니다. | 중앙전파관리소 전파박물관 | [무선통신 서비스 변천 › 라디오방송](https://www.crms.go.kr/lay1/S1T456C458/contents.do) | 2026-12-03 |
| `ho_radio_am` | AM(중파) 방송은 526.5~1,606.5kHz 대역을 9kHz 간격으로 사용합니다. | 중앙전파관리소 전파박물관 | [무선통신 서비스 변천 › 라디오방송](https://www.crms.go.kr/lay1/S1T456C458/contents.do) | 2026-12-03 |
| `ho_radio_reach` | FM 전파는 직진성이 강해 장애물이 있으면 잘 들리지 않을 수 있고, AM은 전파경로의 영향을 덜 받아 멀리까지 닿습니다. | 중앙전파관리소 전파박물관 | [무선통신 서비스 변천 › 라디오방송](https://www.crms.go.kr/lay1/S1T456C458/contents.do) | 2026-12-03 |
| `ho_radio_kbs` | 법에 따라 한국방송공사(KBS)가 재난방송과 민방위경보방송의 주관방송사로 지정되어 있습니다. | 국가법령정보센터 | [방송통신발전 기본법 제40조의2 (법률 제21380호, 2026.8.20 시행)](https://www.law.go.kr/%EB%B2%95%EB%A0%B9/%EB%B0%A9%EC%86%A1%ED%86%B5%EC%8B%A0%EB%B0%9C%EC%A0%84%EA%B8%B0%EB%B3%B8%EB%B2%95/%EC%A0%9C40%EC%A1%B0%EC%9D%982) | 2026-12-03 |
| `ho_radio_tunnel` | 도로·철도·지하철의 터널과 지하공간에는 재난방송과 민방위 경보를 들을 수 있도록 라디오와 DMB 중계설비를 설치해야 합니다. | 국가법령정보센터 | [방송통신발전 기본법 제40조의3 (법률 제21380호, 2026.8.20 시행)](https://www.law.go.kr/%EB%B2%95%EB%A0%B9/%EB%B0%A9%EC%86%A1%ED%86%B5%EC%8B%A0%EB%B0%9C%EC%A0%84%EA%B8%B0%EB%B3%B8%EB%B2%95/%EC%A0%9C40%EC%A1%B0%EC%9D%983) | 2026-12-03 |

## 자동심장충격기(AED)

| id | 문장 | 발행처 | 링크 | 확인일 |
|---|---|---|---|---|
| `ho_aed_power` | 자동심장충격기(AED)는 심폐소생술에 방해되지 않는 곳에 놓고 전원 버튼부터 누릅니다. | 중앙응급의료센터(E-GEN) | [자동심장충격기(AED) 사용법](https://www.e-gen.or.kr/egen/aed_usage.do) | 2026-12-03 |
| `ho_aed_pads` | 패드 한 장은 오른쪽 빗장뼈 아래, 다른 한 장은 왼쪽 젖꼭지 아래의 중간겨드랑선에 붙입니다. | 대한심폐소생협회 | [심폐소생술 › 자동심장충격기(자동제세동기, AED) 사용방법](https://www.kacpr.org/page/page.php?category_idx=3&category1_code=1247206302&category2_code=1527742406&page_idx=1119) | 2026-12-03 |
| `ho_aed_wipe` | 패드를 붙이기 전에 붙일 자리의 땀과 이물질을 닦아 냅니다. | 질병관리청 국가건강정보포털 | [심폐소생술(자동심장충격기 패드 부착)](https://health.kdca.go.kr/healthinfo/biz/health/gnrlzHealthInfo/gnrlzHealthInfo/gnrlzHealthInfoView.do?cntnts_sn=6226) | 2026-12-03 |
| `ho_aed_connect` | 패드와 본체가 따로 떨어져 있는 기종이면 패드 커넥터를 본체에 연결합니다. | 대한심폐소생협회 | [심폐소생술 › 자동심장충격기(자동제세동기, AED) 사용방법](https://www.kacpr.org/page/page.php?category_idx=3&category1_code=1247206302&category2_code=1527742406&page_idx=1119) | 2026-12-03 |
| `ho_aed_analyze` | "분석 중" 음성이 나오면 심폐소생술을 멈추고 환자에게서 손을 뗍니다. | 대한심폐소생협회 | [심폐소생술 › 자동심장충격기(자동제세동기, AED) 사용방법](https://www.kacpr.org/page/page.php?category_idx=3&category1_code=1247206302&category2_code=1527742406&page_idx=1119) | 2026-12-03 |
| `ho_aed_shock` | 충격이 필요할 때만 깜박이는 버튼을 누르고, 누르기 전에 모두가 환자에게서 떨어졌는지 확인합니다. | 대한심폐소생협회 | [심폐소생술 › 자동심장충격기(자동제세동기, AED) 사용방법](https://www.kacpr.org/page/page.php?category_idx=3&category1_code=1247206302&category2_code=1527742406&page_idx=1119) | 2026-12-03 |
| `ho_aed_resume` | 충격을 준 뒤에는 곧바로 가슴압박을 다시 시작합니다. | 대한심폐소생협회 | [심폐소생술 › 자동심장충격기(자동제세동기, AED) 사용방법](https://www.kacpr.org/page/page.php?category_idx=3&category1_code=1247206302&category2_code=1527742406&page_idx=1119) | 2026-12-03 |
| `ho_aed_repeat` | 자동심장충격기(AED)는 2분마다 심장리듬을 반복해서 분석하며, 자동심장충격기 사용과 심폐소생술은 119 구급대가 현장에 도착할 때까지 계속합니다. | 대한심폐소생협회 | [심폐소생술 › 자동심장충격기(자동제세동기, AED) 사용방법](https://www.kacpr.org/page/page.php?category_idx=3&category1_code=1247206302&category2_code=1527742406&page_idx=1119) | 2026-12-03 |

## 가스 밸브 · 분전반 · 정전 조명

| id | 문장 | 발행처 | 링크 | 확인일 |
|---|---|---|---|---|
| `ho_gas_close` | 가스가 새면 먼저 코크와 중간밸브, 용기밸브를 잠그고 창문과 출입문을 열어 환기합니다. | 국민안전24 | [전기·가스 사고 행동요령](https://www.safekorea.go.kr/safekorea-kor/acts/nacts/action-guide.do?category=electircGasAccident&actsHeaderTitle=%EC%A0%84%EA%B8%B0%C2%B7%EA%B0%80%EC%8A%A4+%EC%82%AC%EA%B3%A0&menuSn=4) | 2026-12-03 |
| `ho_gas_no_electric` | 가스가 샜을 때는 스파크로 불이 붙을 수 있으므로 전기기구를 절대 조작하지 않습니다. | 국민안전24 | [전기·가스 사고 행동요령](https://www.safekorea.go.kr/safekorea-kor/acts/nacts/action-guide.do?category=electircGasAccident&actsHeaderTitle=%EC%A0%84%EA%B8%B0%C2%B7%EA%B0%80%EC%8A%A4+%EC%82%AC%EA%B3%A0&menuSn=4) | 2026-12-03 |
| `ho_gas_main` | 가스 사용 중 재난이 나면 연소기 코크와 중간밸브를 잠근 뒤 메인밸브를 잠급니다. 도시가스는 계량기에 부착된 밸브를, LPG 사용시설은 용기밸브를 잠급니다. | 한국가스안전공사 | [재난발생 시 가스안전 국민행동요령(PDF)](https://www.kgs.or.kr/asset/file/foreigner_safety_trick_kor.pdf) | 2026-12-03 |
| `ho_elec_test` | 누전차단기 앞면의 시험 버튼을 눌렀을 때 스위치가 "탁" 하고 내려가면 정상입니다. | 대한민국 정책브리핑(산업자원부) | [겨울철 가스·전기시설 이렇게 관리하세요(2007.11.12)](https://www.korea.kr/news/policyNewsView.do?newsId=148641734) | 2026-12-03 |
| `ho_elec_flood` | 집이 물에 잠기기 시작하면 즉시 분전함 차단기를 내려 전원을 끊고, 젖은 손으로는 전기제품을 만지지 않습니다. | 대한민국 정책브리핑(국민안전처) | [고온다습 여름, 겨울보다 감전사고 2배 많아(2017.7.7)](https://www.korea.kr/news/interviewView.do?newsId=148839243) | 2026-12-03 |
| `ho_light_blackout` | 국민안전24 호우 행동요령: 정전 때 양초를 쓰지 말고 손전등이나 휴대폰을 사용합니다. | 국민안전24 | [호우 행동요령](https://www.safekorea.go.kr/safekorea-kor/acts/nacts/action-guide.do?category=heavyRain&actsHeaderTitle=%ED%98%B8%EC%9A%B0&menuSn=4) | 2026-12-03 |

## 이미 있던 사실과 짝

같은 내용을 말하는 예전 사실이 있으면 낱말을 맞췄습니다. 화면에는 둘 중 하나만 보여 주면 됩니다.

| 새 id | 예전 id | 맞춘 표현 |
|---|---|---|
| `ho_ext_gauge` | `ext_gauge` | "녹색 구간" (화면과 점검 미니게임이 쓰는 이름) |
| `ho_ext_stand` | `ext_2`, `ext_door` | "바람을 등지고", "문을 등지고" |
| `ho_ext_sweep` | `ext_3`, `ext_cover` | "손잡이를 힘껏 움켜쥐고 빗자루로" |
| `ho_ext_small` | `fire_small`, `fire_big` | "불길이 천장까지 닿지 않은 작은 불" |
| `ho_ext_seal`, `ho_ext_pin_body` | `ext_1` | ext_1은 핀을 뽑는다는 것까지만 말합니다 |
| `ho_radio_listen` | `radio_listen` | 조건이 다릅니다(경계경보 / 비상사태). 둘 다 유효 |
| `ho_radio_batteries` | `radio_batt`, `bag_list` | "라디오 건전지는 여분을 충분히" |
| `ho_radio_shelter` | `shelter_rumor` | "SNS로 퍼지는 유언비어에 주의" |
| `ho_radio_blackout` | `power_prep` | "손전등, 비상 식음료, 휴대용 라디오" |
| `ho_radio_signals` | `alert_levels` | "음성방송", "사이렌" |
| `ho_radio_kbs` | `radio_kbs` | "주관방송사로 지정되어 있습니다" |
| `ho_aed_power` | `cpr_aed_steps` | "자동심장충격기(AED)", 전원 먼저 |
| `ho_aed_analyze`, `ho_aed_shock`, `ho_aed_resume` | `cpr_aed_clear` | "바로 가슴압박을 다시 시작" |
| `ho_light_blackout` | `candle_no`, `candle_prep` | 문장 앞에 쪽 이름을 밝힘(공식 자료끼리 양초 안내가 다름) |

## 조사 문장에서 달라진 곳

- 문장 끝을 파일의 다른 사실처럼 "합니다"체로 맞췄습니다(자동심장충격기·가스·전기 문장). 뜻은 그대로입니다.
- 검증에서 "주장보다 약함"으로 나온 문장은 고친 문장을 썼습니다: `ho_ext_pin_force`, `ho_ext_life`, `ho_ext_small`, `ho_aed_repeat`, `ho_gas_no_electric`, `ho_gas_main`.
- 공식 표현이 서로 다른 두 곳은 문장 앞에 출처를 밝혔습니다: `ho_ext_release`(조준 높이), `ho_light_blackout`(양초).
- `ho_gas_main`의 "콕"은 `ho_gas_close`와 같은 "코크"로 적었습니다(같은 부품의 다른 표기).
- `ho_aed_power`, `ho_aed_repeat`는 기기 이름을 예전 사실처럼 "자동심장충격기(AED)"로 적었습니다.
- 출처 링크는 https 쪽을 골랐습니다. `ho_ext_pin_body`는 같은 문장이 있는 소방청 정책브리핑, `ho_ext_seal`은 소방청 119안전신고센터, `ho_gas_no_electric`은 국민안전24 쪽입니다(2026-12-03에 세 쪽 모두 열어 문장을 확인). `ho_ext_sweep`만 https가 없는 정부 쪽이라 http 주소입니다.
- `ho_aed_analyze`는 조사 문장의 "가슴압박을 멈추고"를 출처 원문 낱말대로 "심폐소생술을 멈추고"로 적었습니다(대한심폐소생협회와 중앙응급의료센터 모두 "심폐소생술을 멈추고 환자에게서 손을 뗀다").
- 게임이 이미 싣고 있는 쪽을 이번에 다시 확인한 출처는 제목을 예전 줄과 같은 이름으로 시작하고, 이번에 확인한 부분이나 판을 괄호로 적었습니다: `ext_ho_ps_prepare`(`ps_prepare`), `ext_ho_ps_power`(`ps_power`), `ext_ho_kdca_aed`(`ext_kdca_healthinfo_cpr`), `ext_ho_nfa_apt`(`ext_nfa_apt`, 같은 보도자료의 카드/한컷 판). 출처 목록에는 두 줄로 나오고 확인일이 다릅니다. `ext_ho_law_broadcast_lead`는 예전 `law_broadcast`(법 전체 주소)와 달리 제40조의2 조문 주소입니다.
- 쉬운 한국어 문장에서 `ho_aed_pads`의 "중간겨드랑선"은 "겨드랑이 가운데에서 내려온 선(중간겨드랑선)"으로, `ho_ext_pin_force`의 단위는 "20 N(뉴턴)"으로 풀었습니다. 원문 문장은 그대로입니다.
- `ho_aed_repeat`의 "2분마다"는 기계가 심장리듬을 다시 분석하는 간격입니다. 사람이 "2분마다 교대"한다는 문장은 여전히 쓰지 않습니다.

## 공식 자료가 말하지 않는 것

조사와 별도 검증 둘 다 공식 쪽에서 찾지 못한 내용입니다. 규칙, 정답, 실패 이유로 보여 주지 않습니다.

**소화기**

- 안전핀을 "너무 세게 뽑으면 안 된다". 오히려 반대입니다. 기술기준은 푸는 힘을 20 N 이상 70 N 이하로 정하고, 교육 취재 기사는 핀이 빡빡하다고 적습니다. 공식 자료가 꼽는 실수는 손잡이를 쥔 채 핀을 당기는 것입니다.
- 핀을 돌리거나 비틀어 뽑는다, 봉인 줄을 끊는 구체적인 방법. "봉인 줄을 제거하고 안전핀을 뽑습니다"까지만 있습니다.
- 불에서 몇 m 떨어져 쏘라는 거리. 사용 안내에는 "가까이 접근하여"만 있습니다(최소 3 m는 제품 방사거리 기준).
- 방사 시간 몇 초. 3.3 kg 소화기의 시간을 적은 소방청·한국소방산업기술원 자료는 없습니다(기준은 최소 8초, 그 밖의 숫자는 기사와 일반 수치).
- 소화기를 바닥에 세워 놓고 핀을 뽑는다, 어디를 잡고 옮긴다.
- 한 번 쓰면 재사용 금지. 새 제품 구입을 권하는 수준입니다.
- 손잡이를 쥐면 핀이 "절대" 안 빠진다. 원문은 "잘 빠지지 않으니"입니다.
- 불의 밑동만 겨눈다. 대구소방은 "아래쪽에서", 소방청 119안전신고센터는 "위쪽부터 덮어씌우듯", 국민재난안전포털은 "불 쪽으로"입니다. 판정은 "불이 난 곳을 좌우로 쓸기"로 둡니다.
- "불이 천장에 닿으면 대피"라는 문장 그대로. 있는 것은 "천장까지 닿지 않은 작은 불이라면 끈다"와 "불길이 커지면 대피"입니다.

**라디오**

- FM은 안테나를 뽑고 AM은 본체를 돌린다는 수신 요령, 전원·밴드·다이얼을 다루는 순서. 기기 사용법일 뿐 정부 안내가 아닙니다(제품마다 다릅니다).
- 서울 KBS 1라디오 AM 711 kHz. FM 97.3 MHz도 KBS 자료가 아니라 서울시 훈련 공지로만 확인했고, 지역마다 주파수가 달라 사실 문장으로 넣지 않았습니다.
- 법이 "KBS 제1라디오" 채널을 지정한다. 법은 한국방송공사(법인)를 주관방송사로 지정합니다.
- 손으로 돌려 충전하는 라디오를 가정에 권한다, 몇 분 돌리면 몇 분 듣는다.
- 건전지의 규격과 개수. "여분을 충분히"만 있습니다.
- 모든 스마트폰에서 FM 라디오가 된다, 이어폰을 꽂아야 잡힌다, DMB나 스마트폰으로 재난방송을 들으라.
- 지하에서 안 잡히면 출입구 쪽으로 가라. 확인된 것은 중계설비 설치 의무(`ho_radio_tunnel`)뿐입니다.

**자동심장충격기**

- 커넥터 연결이 누구나 거치는 독립 단계. 공식 문구는 "분리되어 있는 경우에는 연결"입니다(`ho_aed_connect`).
- "모두 물러나세요" 외침이 대한심폐소생협회·중앙응급의료센터 쪽에 있다. 이 문구는 소방청 교재에만 있습니다. 대사로 쓰는 것은 괜찮지만 이 표의 출처를 붙이지 않습니다.
- 전원 버튼이나 충격 버튼의 색, 충격 에너지, 충전에 걸리는 초.
- "2020년 가이드라인" 표기. 최신은 2025년 개정입니다.

**가스 · 전기 · 조명**

- 밸브 손잡이를 배관과 직각으로 돌리면 잠긴다. 공식 문구는 "잠근다"뿐입니다. 방향은 조작 연출로만 쓰고 사실로 적지 않습니다.
- 가스가 새면 "밖으로 나가서" 신고, "콘센트"를 만지지 말라. 공식 표현은 119 신고와 "전기기구"입니다.
- 누전차단기 시험 버튼의 색, "한 달에 한 번". 시험 버튼 설명은 2007년 산업자원부 자료 하나뿐입니다(`ho_elec_test`).
- 단순 정전 때 차단기를 내린다. 차단기를 내리는 것은 침수, 감전 사고, 태풍·호우 대피 때입니다. 정전 때는 플러그를 뽑고 스위치를 끕니다(`power_home`).
- 양초는 "절대" 금지. 호우 요령은 쓰지 말라고 하고, 비상사태 요령은 준비물로 듭니다.
- 방연마스크 착용법, 젖은 수건이 유독가스를 걸러 준다는 효과 설명.

## 조사했지만 넣지 않은 문장

- 제품 기준 수치(방사거리 최소 3 m, 방사시간 최소 8초), 시민기자 기사 수치(3.3 kg 13초): 파일 규칙상 방사 시간 수치는 쓰지 않습니다. 잔량 게이지 연출의 근거로만 참고합니다.
- "당황하면 손잡이부터 잡는다"(서울시 시민기자 기사), "사용한 소화기는 새 제품으로"(세종소방본부 권고): 같은 내용의 공식 문장이 이미 있거나 권고 수준입니다.
- 2025년 훈련의 KBS 제1라디오 실황방송, 서울 FM 97.3 MHz, 터널 수신 불량 조사(2023년), 스마트폰 FM(2017년 발표), 동대문구 비상용품함: 한 번의 행사나 한 지역, 오래된 발표입니다.
- 문손잡이를 손등으로 만져 보기, 젖은 수건과 낮은 자세: 이미 `fire_door`, `fire_big`이 있습니다.
