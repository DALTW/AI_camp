# 프로젝트 진행 현황

## 목적

현재 Unity 콘텐츠의 진행 중인 작업과 구현 스크립트를 정리하여 프로젝트 진행 상황을 파악한다. 완료한 작업의 이력은 `work-logs/` 디렉터리가 담당한다.

## 현재 진행 중인 작업

<!--
작업마다 아래 형식을 반복한다.
상태: 진행 중 / 사용자 결정 대기 / 사용자 작업 대기 / 사용자 확인 대기 / 중단
진행 중인 작업이 없으면 '- 없음.'으로 작성한다.

- 작업: 플레이어 키보드 조작 구현
- 상태: 사용자 확인 대기
- 작업 문서: [작업 기록](work-logs/YYYY-MM-DD-NN-작업명.md)
-->

- 없음.

## 작업 이력

<!--
작업 이력은 이 문서에 나열하지 않는다. 같은  목록이 두 곳에 있으면 어긋나기 때문이다.
-->
- 완료된 작업의 이력은 `work-logs/`에서 `TEMPLATE.md`와 위 「현재 진행 중인 작업」에 연결된 문서를 제외한 작업 문서로 확인한다.
- 각 작업의 완료 여부와 완료일은 문서 상단의 `상태`에서 확인하고, 진행 및 사용자 확인 결과는 `진행 현황`과 `사용자 작업`에서 확인한다.


## 구현 스크립트

<!--
직접 구현한 C# 파일을 아래 형식으로 기록한다.
파일 경로는 프로젝트 루트 기준의 링크로 작성하고, 역할은 핵심 책임을 한 문장으로 요약한다.
아래 파일은 형식 예시이며, 실제 목록에는 존재하는 파일만 등록한다.

| 파일 | 역할 |
|---|---|
| [Assets/Editor/WhiteCubeGalleryBuilder.cs](Assets/Editor/WhiteCubeGalleryBuilder.cs) | 화이트 큐브 전시공간의 씬, 머티리얼, 조명과 프리뷰를 생성한다. |
| [Assets/Scripts/CarController.cs](Assets/Scripts/CarController.cs) | 플레이어의 가속·제동·조향을 처리한다. |
-->

| 파일 | 역할 |
|---|---|
| [Assets/Scripts/FirstPersonDriver.cs](Assets/Scripts/FirstPersonDriver.cs) | 캡슐 플레이어의 1인칭 이동, 운전석 탑승과 카메라 회전을 처리한다. |
| [Assets/Scripts/PreIgnitionExam.cs](Assets/Scripts/PreIgnitionExam.cs) | 탑승 준비, 안전띠 착용과 수동 시동을 처리하고 운전장치 점검으로 이어 준다. |
| [Assets/Scripts/ManualVehicleChecks.cs](Assets/Scripts/ManualVehicleChecks.cs) | 기어변속, 전조등, 방향지시등 및 와이퍼의 조작과 점검 결과를 처리한다. |

