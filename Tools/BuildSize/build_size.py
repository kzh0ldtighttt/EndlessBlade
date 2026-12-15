"""Web 빌드 용량 측정 도구 (재사용). 빌드 전후 비교에 같은 방식으로 쓴다.

사용법 (프로젝트 루트에서):
  python Tools/BuildSize/build_size.py <빌드 폴더> [--log <Editor.log>] [--since <바이트 오프셋>] [--match 문자열 ...]
    - 빌드 폴더 전체 크기, Build/*.data 크기를 출력한다.
    - Editor.log에서 (--since 이후) 마지막 빌드 리포트의 분류별 크기(Textures 등)와
      'Used Assets' 목록 중 --match 문자열을 포함하는 줄을 출력한다.
  Editor.log 기본 위치: %LOCALAPPDATA%/Unity/Editor/Editor.log
"""
import glob, os, sys


def dir_size(path):
    return sum(os.path.getsize(os.path.join(r, f)) for r, _, fs in os.walk(path) for f in fs)


def main(argv):
    build = argv[0]
    log = os.path.join(os.environ.get("LOCALAPPDATA", ""), "Unity", "Editor", "Editor.log")
    since, matches = 0, []
    i = 1
    while i < len(argv):
        if argv[i] == "--log": log = argv[i + 1]; i += 2
        elif argv[i] == "--since": since = int(argv[i + 1]); i += 2
        elif argv[i] == "--match": i += 1
        else: matches.append(argv[i]); i += 1
    total = dir_size(build)
    print(f"빌드 폴더 전체: {total} B ({total / 1048576:.2f} MB)")
    for f in sorted(glob.glob(os.path.join(build, "Build", "*"))):
        print(f"  {os.path.basename(f)}: {os.path.getsize(f)} B ({os.path.getsize(f) / 1048576:.2f} MB)")
    with open(log, "rb") as fh:
        fh.seek(since)
        text = fh.read().decode("utf-8", "replace")
    start = text.rfind("Build Report")
    if start < 0: print("Editor.log에 빌드 리포트 없음"); return 1
    section = text[start:]
    lines = section.splitlines()
    print("빌드 리포트(분류별):")
    for ln in lines[1:20]:
        if ln.strip().startswith("Used Assets"): break
        if ln.strip(): print("  " + ln.strip())
    if matches:
        print("Used Assets 중 일치:")
        for ln in lines:
            if any(m in ln for m in matches): print("  " + ln.strip())
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
