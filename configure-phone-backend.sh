#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
host="$(scutil --get LocalHostName).local"
python3 - "$host" <<'PY2'
from pathlib import Path
import sys, re
host=sys.argv[1]
if not re.fullmatch(r'[A-Za-z0-9-]+\.local',host): raise SystemExit('Unexpected local hostname: '+host)
p=Path('Roadrunner/BackendConnection.cs')
s=p.read_text()
s=re.sub(r'public const string DeviceBaseUrl = "[^"]*";',f'public const string DeviceBaseUrl = "http://{host}:5092";',s)
p.write_text(s)
print('Phone backend: http://'+host+':5092')
print('Map key website restriction: http://'+host+':5092/*')
PY2
