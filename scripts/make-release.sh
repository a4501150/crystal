set -euo pipefail
cd /Users/jinyangli/src/Crystal
echo "== server-data.zip (deflate) =="
zip -q -r .release-staging/server-data.zip GameData/Server/English GameData/Server/Chinese GameData/Maps
ls -lh .release-staging/server-data.zip
echo "== client parts (store, <=1.9GiB) =="
python3 - <<'PY'
import os, subprocess
files = []
for root in ['GameData/Assets/Data','GameData/Assets/Map','GameData/Assets/Sound']:
    for dp, dn, fn in os.walk(root):
        for f in fn:
            p = os.path.join(dp, f)
            files.append((os.path.getsize(p), p))
files.sort(reverse=True)
CAP = 1900*1024*1024
groups = []
for size, p in files:
    for g in groups:
        if g[0] + size <= CAP:
            g[0] += size; g[1].append(p); break
    else:
        groups.append([size, [p]])
print(len(groups), 'parts')
for i, (tot, ps) in enumerate(groups, 1):
    out = f'.release-staging/client-data-{i:02d}.zip'
    subprocess.run(['zip','-q','-0', out] + ps, check=True)
    print(out, round(tot/1024/1024), 'MB', len(ps), 'files')
PY
echo ALL_ZIPS_DONE
