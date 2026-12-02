import io, subprocess, sys, re
root = sys.argv[1]
out = subprocess.run([sys.executable, sys.argv[2]], capture_output=True).stdout.decode('utf-8').replace('\r\n', '\n')
monsters, coins = out.strip().split('\n\n')
path = root + '/GameData/Balance.md'
text = io.open(path, encoding='utf-8').read()
head = text[:text.index('## 몬스터 (S-W)')]
note = '''## 몬스터 (S-W)

- 체력·속도는 게임에서 쓰는 값 그대로입니다. 스테이지·웨이브에 따라 값을 키우던 배율(예전: 진행도 = (스테이지 − 1) × 5 + 웨이브, 종류별 배율, 웨이브 배율 0.9·1·1.05·1.15)은 캠페인 규칙에서 모두 1로 두었고, 그때 게임에 나오던 값을 이 표에 옮겨 적었습니다 (예: 1-1 일반 14 → 12.6)

- 1-1의 탱커병(체력 675)은 일부러 못 잡게 둔 적입니다: 코어에 닿아 체력이 1 줄어드는 것을 보여 주는 수업 장면(1-1 E05)이고, 1-1의 전사 한 대(피해 7)로는 쓰러뜨릴 수 없습니다

- 보스는 졸개를 모두 처치한 뒤 나오고, 코어에 닿으면 체력 12를 깎습니다

- 표에 없는 능력치(적 asset): 힐러는 2.5초마다 반경 3 안의 다른 적 체력 +10, 보호막병은 3초마다 반경 2.5 안의 다른 적에게 보호막 12, 반사병은 3초 보통 → 2초 반사를 되풀이, 스택 지네는 4초마다 마디 +1 (최대 8). 큐·스택 지네는 한 줄이 한 마리(총 출현 수 = 마디 수)

| S-W  | 종류       | 총 출현 수 | 출현(초)   | 스폰 간격(초) | 체력         | 속도          | 마지막 출현(초) |
|:----:|:--------:| ------:| -------:| --------:| ----------:| -----------:| ---------:|
'''
io.open(path, 'w', encoding='utf-8', newline='\n').write(head + note + monsters + '\n')
# Award.md: the coin table's rows from the kills (start coins: 100 at 1-1 and 2-1)
apath = root + '/GameData/Award.md'
atext = io.open(apath, encoding='utf-8').read().replace('\r\n', '\n')
a = atext.index('|:----:| -----:| ---:| ------------:|\n') + len('|:----:| -----:| ---:| ------------:|\n')
rows = []
for line in coins.split('\n'):
    cells = [c.strip() for c in line.strip('|').split('|')]
    start = '100' if cells[0] in ('1-1', '2-1') else '-'
    rows.append('| %-4s | %-5s | %-3s | %-12s |' % (cells[0], start, cells[2], cells[3]))
io.open(apath, 'w', encoding='utf-8', newline='\n').write(atext[:a] + '\n'.join(rows) + '\n')
print('balance rows', len(monsters.split('\n')), 'coin rows', len(rows))
