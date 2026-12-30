#!/usr/bin/env bash
# Isolated pinned PyYAML for shell-blank-race probe-policy guard (PEP 668 safe).
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
REQ="${ROOT}/scripts/windows/shell-blank-race-pyyaml-requirements.txt"
VENV="${ROOT}/.venv-shell-blank-pyyaml"

python3 -m venv "${VENV}"
"${VENV}/bin/python" -m pip install --upgrade pip
"${VENV}/bin/python" -m pip install --require-hashes -r "${REQ}"

if [[ -n "${GITHUB_PATH:-}" ]]; then
  echo "${VENV}/bin" >> "${GITHUB_PATH}"
else
  export PATH="${VENV}/bin:${PATH}"
  echo "PATH_PREFIX=${VENV}/bin"
fi

"${VENV}/bin/python" -c "import yaml; print('PYYAML_OK', yaml.__version__)"
