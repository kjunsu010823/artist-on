# Unity 컴파일 검사

Unity 라이선스나 에디터 실행 없이, 설치된 에디터에 들어 있는 C# 컴파일러와 엔진 DLL로 `src/game` 스크립트를 컴파일한다.

```bash
bash tools/unity-check/compile.sh "C:/Users/<사용자>/Unity/6000.6.11f1/6000.6.11f1/Editor"
```

- uGUI 2.6.0은 에디터 설치본의 소스를 먼저 컴파일해서 쓴다
- 개발 빌드(`UNITY_EDITOR` · `DEVELOPMENT_BUILD`)와 일반 빌드 두 번 컴파일해 `#if` 양쪽을 확인한다
- `Editor/` 폴더 스크립트(UnityEditor API)는 빼고 검사한다
- 씬 · 프리팹 연결과 실행은 확인하지 못한다. 그건 에디터에서 연다
