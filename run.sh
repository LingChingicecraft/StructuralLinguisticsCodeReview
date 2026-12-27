#!/usr/bin/env bash
# run.sh —— 唯一入口（设计文档 §8：CLI 即终态）
#
# 职责（按顺序）：
#   1. L0 静态军规检查（不调 LLM，纯文本）
#   2. 生成 L1 报告（py_glue/dump_outputs.py 调 LLM，落盘 artifacts/）
#   3. L1 行为冒烟断言（tests/smoke/test_behavior.py，读 artifacts/）
#   4. F# 验弹室（dotnet run --project harness：解析 + 指纹 + 结构不变量）
#
# 接口（设计文档 §8）：
#   - 退出码：CI 消费；任何一步失败即非 0
#   - stdout：人扫
#   - artifacts/：原始报告落盘（gitignore），供版本 diff
#
# 行为约定：
#   - 四个阶段都会运行（不因前一阶段失败而提前停止），最后汇总失败数；
#     这样一次运行就能看到全部红项，而不是修一个跑一次。
#   - 任一阶段失败，退出码为 1；全部通过为 0。
#   - 参数错误退出码为 2；离线重跑但 artifacts/ 为空退出码为 3。
#
# 环境变量（可选）：
#   LLM_API_KEY / WDLINK_API_KEY / DEEPSEEK_API_KEY   LLM 调用所需
#   RUN_SKIP_LLM=1    跳过 LLM 调用，复用已有 artifacts/（离线重跑用）
#   RUN_SKIP_L0=1     跳过 L0 静态检查（一般不推荐）
#   RUN_SKIP_FSHARP=1 跳过 F# 验弹室（仅调试用）
#   RUN_ATTEMPTS      每个 fixture 的调用次数（默认 1）
#   RUN_MAX_CALLS     成本阀（默认 20）
#   RUN_MODEL         模型名（默认见 py_glue/dump_outputs.py）
#
# 用法：
#   bash run.sh              # 完整运行
#   bash run.sh --skip-llm   # 离线：只跑 L0 + L1 断言 + F#
#   bash run.sh --help       # 帮助

set -uo pipefail

# 以脚本所在目录为仓库根，保证从任何工作目录调用都能找到文件。
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$ROOT"

# 跨平台 Python 命令：优先 python3（Linux/macOS），退回 python（Windows）。
PYTHON="${PYTHON:-}"
if [ -z "$PYTHON" ]; then
  if command -v python3 >/dev/null 2>&1; then
    PYTHON="python3"
  else
    PYTHON="python"
  fi
fi

# 跨平台 dotnet 命令。
DOTNET="${DOTNET:-dotnet}"

# 解析命令行参数：只接受 --skip-llm / --skip-l0 / --skip-fsharp / --help。
SKIP_LLM="${RUN_SKIP_LLM:-0}"
SKIP_L0="${RUN_SKIP_L0:-0}"
SKIP_FSHARP="${RUN_SKIP_FSHARP:-0}"
for arg in "$@"; do
  case "$arg" in
    --skip-llm) SKIP_LLM=1 ;;
    --skip-l0) SKIP_L0=1 ;;
    --skip-fsharp) SKIP_FSHARP=1 ;;
    -h|--help)
      sed -n '2,35p' "$0"
      exit 0
      ;;
    *)
      echo "未知参数：$arg（用 --help 查看用法）" >&2
      exit 2
      ;;
  esac
done

# 失败计数：每阶段失败就 +1，最后据此决定退出码。
FAILURES=0

# 打印阶段标题，便于人扫 stdout。
section() {
  printf '\n=== %s ===\n' "$1"
}

# 记录一个阶段的失败：打印一行并累加计数。
mark_failure() {
  echo "!! 阶段失败：$1" >&2
  FAILURES=$((FAILURES + 1))
}

# 第 1 步：L0 静态军规检查。不调 LLM，纯文本检查，每次都要过。
if [ "$SKIP_L0" != "1" ]; then
  section "L0 静态军规检查"
  if ! "$PYTHON" -m unittest discover -s tests/static -v; then
    mark_failure "L0 静态军规检查"
  fi
else
  section "跳过 L0 静态检查"
fi

# 第 2 步：生成 L1 报告。调用 LLM，落盘 artifacts/。
# 若 RUN_SKIP_LLM=1 或 --skip-llm，则复用已有 artifacts/（要求非空）。
if [ "$SKIP_LLM" != "1" ]; then
  section "生成 L1 报告（调用 LLM）"
  # 构造参数数组：RUN_MODEL 未设置时不传 --model，交给脚本默认值。
  LLM_ARGS=(
    --fixtures tests/smoke/fixtures/
    --out artifacts/
    --attempts "${RUN_ATTEMPTS:-1}"
    --max-calls "${RUN_MAX_CALLS:-20}"
  )
  if [ -n "${RUN_MODEL:-}" ]; then
    LLM_ARGS+=(--model "$RUN_MODEL")
  fi
  if ! "$PYTHON" py_glue/dump_outputs.py "${LLM_ARGS[@]}"; then
    mark_failure "生成 L1 报告"
    # 报告生成失败后，后续断言必然失败；仍然继续跑，让失败信息完整。
  fi
else
  section "跳过 LLM 调用（复用 artifacts/）"
  if [ -z "$(ls -A artifacts/ 2>/dev/null || true)" ]; then
    echo "artifacts/ 为空，无法离线重跑；请先不带 --skip-llm 运行一次。" >&2
    exit 3
  fi
fi

# 第 3 步：L1 行为冒烟断言（Python 侧：结构断言 + 指纹 + 各 fixture 预期）。
section "L1 行为冒烟断言（Python）"
if ! "$PYTHON" -m unittest tests.smoke.test_behavior -v; then
  mark_failure "L1 行为冒烟断言（Python）"
fi

# 第 4 步：F# 验弹室（解析 + 指纹 + 结构不变量）。
if [ "$SKIP_FSHARP" != "1" ]; then
  section "F# 验弹室"
  if ! "$DOTNET" run --project harness/harness.fsproj; then
    mark_failure "F# 验弹室"
  fi
else
  section "跳过 F# 验弹室"
fi

# 汇总：全部通过才退出 0；否则退出 1（CI 可据此判定）。
section "汇总"
if [ "$FAILURES" -eq 0 ]; then
  echo "全部阶段通过。"
  exit 0
else
  echo "失败阶段数：$FAILURES" >&2
  exit 1
fi
