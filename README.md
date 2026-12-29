# LEGO Marvel Super Heroes 한국어 패치 (Korean Patch)

[![Latest Release](https://img.shields.io/github/v/release/Yenos451/Lego-Marvel-Super-Heroes-Korean-Patch?label=%EC%B5%9C%EC%8B%A0%20%EB%A6%B4%EB%A6%AC%EC%A6%88&color=2563EB)](https://github.com/Yenos451/Lego-Marvel-Super-Heroes-Korean-Patch/releases/latest)
[![Code License: MPL 2.0](https://img.shields.io/badge/Code-MPL_2.0-0E7490)](LICENSE)
[![Translation License: CC BY-NC-SA 4.0](https://img.shields.io/badge/Translation-CC_BY--NC--SA_4.0-047857)](licenses/CC-BY-NC-SA-4.0.txt)
[![Font License: SIL OFL 1.1](https://img.shields.io/badge/Font-SIL_OFL_1.1-B45309)](licenses/OFL-NotoSansKR.txt)

> **바로 다운로드 (최신 릴리즈)**  
> - **릴리즈 페이지 이동**: [최신 버전 다운로드 (Releases)](https://github.com/Yenos451/Lego-Marvel-Super-Heroes-Korean-Patch/releases/latest)  
> - **한글 패처 직접 다운로드**: [LMSH_Korean_Patcher.exe](https://github.com/Yenos451/Lego-Marvel-Super-Heroes-Korean-Patch/releases/latest/download/LMSH_Korean_Patcher.exe) (단일 파일 · 별도 ZIP/폰트 설치 불필요)  
> - **번역 에디터 직접 다운로드**: [LMSH_Translation_Editor.exe](https://github.com/Yenos451/Lego-Marvel-Super-Heroes-Korean-Patch/releases/latest/download/LMSH_Translation_Editor.exe) (선택 사항)

Steam 정품 **LEGO® Marvel Super Heroes**를 위한 비파괴(Non-Destructive) 한국어 패치 프로젝트입니다.  
원본 게임 실행 파일(`LEGOMARVEL.exe`)이나 아카이브(`GAME*.DAT`)를 일절 수정하지 않으며, 사용자가 보유한 정품 게임 파일에서 로컬로 패치(`PATCH.DAT`)를 생성해 적용합니다.

---

## 주요 특징

- **단일 실행 파일(`.exe`) 설치**: 압축 해제(ZIP)나 별도 폴더 없이 `LMSH_Korean_Patcher.exe` 하나만 실행해 원클릭 설치 및 제거 가능
- **100% 한국어 번역**:
  - 메뉴·UI·설정·도전과제·캐릭터/탈것 이름·힌트·전체 스토리/허브 자막 등 PC/All 텍스트 **3,702 / 3,702 항목(100%)** 번역
  - 크레딧 직책명·제목 번역 지원 (개발자 성명은 원문 영문 유지)
  - 마블 코믹스/MCU 원작 캐릭터 관계에 맞춘 존댓말·반말 말투 통일 ([용어집 및 말투 가이드](data/glossary.md))
- **원작 스타일 단일 한글 폰트 내장 (별도 폰트 설치 불필요)**:
  - 오픈 라이선스 폰트인 **`Noto Sans KR Black`**(SIL OFL 1.1)을 실행 파일에 직접 내장하여, Windows에 폰트를 따로 설치하지 않아도 모든 환경에서 동일한 품질의 한글 폰트를 생성
  - 정품 `GAME.DAT`의 원본 영문·버튼 아이콘 아틀라스를 유지하면서, WPF DirectWrite 기반으로 장평 90%·기울기 -10°·둥근 외곽선·4096×4096 DXT5 한글 글리프를 로컬 생성
- **경량 프록시 로더 (`XAPOFX1_5.dll`) 포함**:
  - 콘솔 전용 `"upd:\"` 경로 우회로 `PATCH.DAT` 네이티브 오버라이드 활성화
  - 게임 재시작 시 자막 옵션(`SubtitlesEnabled`)이 꺼짐으로 초기화되는 바닐라 버그 수정
  - 자막 출력 루틴의 레거시 `0xAC` 바이트 치환으로 한글(`러`, `리`, `구`, `달`, `사`, `슬`, `재`, `크` 등)이 `☒`로 깨지던 바닐라 UTF-8 버그 수정
  - `dinput8.dll` 대신 `XAPOFX1_5.dll` 프록시를 사용해 **디스코드(Discord) 오버레이 완벽 호환**
- **전용 번역 에디터 (`LMSH_Translation_Editor.exe`) 제공**:
  - 정품 `GAME.DAT`에서 영어 원문을 메모리로 실시간 로드해 원문·번역을 나란히 보며 수정 가능
  - 실시간 태그 검증(`[[...]]`, `~0..~9`/`~~`, `%s/%d`), 화자별 필터, 용어집 보기, **저장 + 게임 즉시 적용** 지원
- **Windows 시스템 테마 자동 연동**: 라이트/다크 모드 및 네이티브 타이틀바 색상 자동 적용

---

## 설치 및 사용 방법

### 1. 한글 패치 설치 (일반 사용자)
1. [최신 릴리즈 페이지](https://github.com/Yenos451/Lego-Marvel-Super-Heroes-Korean-Patch/releases/latest)에서 **`LMSH_Korean_Patcher.exe`**(단일 파일)를 다운로드합니다.
2. `LMSH_Korean_Patcher.exe`를 실행합니다.
   - Steam에 설치된 `LEGO Marvel Super Heroes` 경로를 자동으로 감지합니다.
   - 한글 폰트(`Noto Sans KR Black`)가 내장되어 있어 별도의 폰트 설치나 선택 과정 없이 바로 적용됩니다.
3. **`한글 패치 설치 / 업데이트`** 버튼을 클릭합니다. (최초 폰트 생성 시 약 10~20초 소요, 이후 캐시 재사용 시 약 2초)
4. Steam에서 게임을 실행합니다.

### 2. 한글 패치 제거 (원본 복구)
- `LMSH_Korean_Patcher.exe`에서 **`패치 제거 (원본 복구)`** 버튼을 클릭하거나, 게임 폴더에서 `PATCH.DAT`와 `XAPOFX1_5.dll` 두 파일만 삭제하면 즉시 100% 원본 상태로 돌아갑니다.

### 3. 번역 수정 (`LMSH_Translation_Editor.exe`)
1. `LMSH_Translation_Editor.exe`를 실행합니다. (단독 실행 시 자동으로 `data/` 폴더를 생성합니다.)
2. 파일·화자·검색 필터로 원하는 대사를 찾아 수정한 뒤 **`저장 + 게임에 바로 적용`**을 누르면 `PATCH.DAT`가 즉시 갱신됩니다.

---

## 시스템 요구 사항

- **OS**: Windows 10 / 11 (64-bit)
- **런타임**: .NET Framework 4.0 이상 (Windows 10/11 기본 내장)
- **게임**: Steam 정품 `LEGO Marvel Super Heroes`
- **한글 폰트**: `Noto Sans KR Black` 단일 내장 (별도 설치 불필요)

---

## 소스에서 직접 빌드하기

빌드 도구에는 외부 패키지(NuGet 등)가 필요하지 않습니다.

1. **32-bit 프록시 로더 빌드** (Visual Studio C++ x86 빌드 도구 필요):
   ```powershell
   # Debug 빌드
   .\loader\build_loader.ps1 -Configuration Debug

   # Release 빌드
   .\loader\build_loader.ps1 -Configuration Release
   ```
2. **단일 EXE 패처·에디터 및 CLI 빌드** (Windows 기본 .NET Framework 4.0 `csc.exe` 사용):
   ```powershell
   # Debug 빌드 -> build\debug\
   .\tools\build_tools.ps1 -Configuration Debug

   # Release 빌드 -> build\release\
   .\tools\build_tools.ps1 -Configuration Release
   ```

---

## 저작권 및 라이센스

- **소스 코드·패치 도구·아이콘 (`loader/`, `tools/`)**: **Mozilla Public License 2.0 (MPL-2.0)** 라이센스를 따릅니다. 자세한 내용은 [LICENSE](LICENSE)를 참고하세요.
- **한국어 번역 데이터 및 용어집 (`data/`)**: `data/translations/*.tsv`, `data/credits_titles.tsv`, `data/glossary.md`를 포함한 모든 한국어 번역 데이터는 **Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International (CC BY-NC-SA 4.0)** 라이센스를 따릅니다. (저작자 표시 · 비영리 · 동일조건변경허락 — 전문: [licenses/CC-BY-NC-SA-4.0.txt](licenses/CC-BY-NC-SA-4.0.txt))
- **내장 한글 폰트 (`Noto Sans KR Black`)**: 본 프로젝트 및 단일 실행 파일에는 Google Fonts 배포판 `Noto Sans KR Black` (`tools/assets/fonts/NotoSansKR-Black.ttf`, Copyright 2014-2021 Adobe)이 포함되어 있으며, **SIL Open Font License 1.1 (OFL-1.1)** 라이센스를 따릅니다. (전문: [licenses/OFL-NotoSansKR.txt](licenses/OFL-NotoSansKR.txt))
- 위 세 가지 라이센스 전문은 패처·에디터 실행 파일 내 **`라이선스 정보`** 창에서도 직접 확인할 수 있습니다.
- **저작권 준수 원칙**: 본 리포지토리 및 릴리즈 실행 파일에는 원본 게임의 실행 파일, 아카이브(`.DAT`), 원본 폰트/텍스처 에셋, 원본 영어 대본 전문이 일절 포함되지 않습니다. 모든 패치 파일은 사용자가 합법적으로 보유한 정품 게임 파일에서 로컬로 생성됩니다.
- `LEGO®`, `MARVEL`, `LEGO Marvel Super Heroes` 및 관련 상표권·저작권은 각 권리자(TT Games, Warner Bros. Interactive Entertainment, The LEGO Group, Marvel Entertainment)에 귀속됩니다.
