# 힌트

코드 편집기의 '힌트' 버튼이 웨이브마다, 로봇마다 보여 주는 코드

- 표의 칸에는 아래 '코드'에 있는 코드 이름을 적음. '-' : 그 웨이브에 그 로봇이 없음 (힌트 버튼이 안 보임). 탱커는 2-6부터 줄곧 while True: block()

- 원거리 로봇 A·B·C는 배치한 순서 (첫 번째·두 번째·세 번째 원거리 로봇). 근접 로봇은 몇 대든 같은 코드

- 수업이 코드를 가르치는 로봇은 그 수업의 코드, 나머지는 그때까지 받은 블록만으로 짠 가장 좋은 코드 (근접 로봇은 block()을 받은 3-2부터 3-4까지와 4-4부터 4-5까지 slash() 대신 block(): 시뮬레이션에서 새는 적이 더 적음. 4-1 ~ 4-3은 slash()가 나음). 라이브러리 칸은 그 웨이브의 라이브러리 함수(4-2 보상으로 열림)

- 블록·자연어 탭에서는 그 탭의 블록 그림으로, 파이썬 탭에서는 색을 입힌 글로 보임. 코드를 고치면 Tools > Develop > 예제 힌트 그림 만들기로 그림을 다시 만듦 (그 전에는 글로 보임)

- 검사 (Tests/Defense): 모든 코드가 그 웨이브까지 받은 블록만 쓰고, 로봇들이 저마다 자기 힌트 코드로 싸워 레벨업 없이 웨이브를 클리어함

| S-W  | 근접 로봇        | 원거리 로봇 A      | 원거리 로봇 B      | 원거리 로봇 C      | 탱커 로봇     | 라이브러리      |
|:----:|:------------:|:-------------:|:-------------:|:-------------:|:---------:|:----------:|
| 1-1  | 베기           | -             | -             | -             | -         | -          |
| 1-2  | 베기           | -             | -             | -             | -         | -          |
| 1-3  | 반복 베기        | -             | -             | -             | -         | -          |
| 1-4  | 반복 베기        | -             | -             | -             | -         | -          |
| 1-5  | 반복 베기        | -             | -             | -             | -         | -          |
| 2-1  | 반복 베기        | 가까운 적 쏘기     | -             | -             | -         | -          |
| 2-2  | 반복 베기        | 가까운 적 쏘기     | 가까운 적 쏘기     | -             | -         | -          |
| 2-3  | 사거리 안에서 베기   | 가까운 적 쏘기     | 가까운 적 쏘기     | -             | -         | -          |
| 2-4  | 사거리 안에서 베기   | 가까운 적 쏘기     | 가까운 적 쏘기     | -             | -         | -          |
| 2-5  | 사거리 안에서 베기   | 쓰러질 때까지 쏘기   | 쓰러질 때까지 쏘기   | -             | -         | -          |
| 2-6  | 사거리 안에서 베기   | 가까운 적 쏘기     | 가까운 적 쏘기     | -             | 계속 막기       | -          |
| 2-7  | 사거리 안에서 베기   | 가까운 적 쏘기     | 가까운 적 쏘기     | 가까운 적 쏘기     | 계속 막기       | -          |
| 3-1  | 사거리 안에서 베기   | 사거리 벗어나면 놓기   | 사거리 벗어나면 놓기   | 사거리 벗어나면 놓기   | 계속 막기       | -          |
| 3-2  | 사거리 안에서 막기   | 단단한 적만 쏘기     | 단단한 적만 쏘기     | 단단한 적만 쏘기     | 계속 막기       | -          |
| 3-3  | 반사병 빼고 베기    | 앞에서부터 찾아 쏘기   | 앞에서부터 찾아 쏘기   | 앞에서부터 찾아 쏘기   | 계속 막기       | -          |
| 3-4  | 반사병 빼고 막기    | 앞에서부터 찾아 쏘기   | 앞에서부터 찾아 쏘기   | 앞에서부터 찾아 쏘기   | 계속 막기       | -          |
| 4-1  | 지네 앞 마디 베기   | 큐 지네 쏘기       | 큐 지네 쏘기       | 큐 지네 쏘기       | 계속 막기       | -          |
| 4-2  | 지네 앞 마디 베기   | 큐·스택 지네 쏘기    | 큐·스택 지네 쏘기    | 큐·스택 지네 쏘기    | 계속 막기       | -          |
| 4-3  | 지네 앞 마디 베기   | 지네 함수 부르기     | 지네 함수 부르기     | 지네 함수 부르기     | 계속 막기       | 지네 함수      |
| 4-4  | 지네 앞 마디 베기   | 지네 함수 부르기     | 잎 함수 부르기      | 잎 함수 부르기      | 계속 막기       | 지네와 잎 함수   |
| 4-5  | 지네 앞 마디 막기   | 지네 함수 부르기     | 잎 함수 부르기      | 잎 함수 부르기      | 계속 막기       | 지네와 잎 함수   |

## 코드

이름(### 줄) 바로 아래 코드 칸에 파이썬으로 적음. 들여쓰기는 4칸

### 베기

```python
slash()
```

### 반복 베기

```python
while True:
    slash()
```

### 사거리 안에서 베기

```python
while True:
    enemy = get_nearest_enemy()
    if enemy.distance(get_my_pos()) <= my_attack_range():
        slash()
```

### 반사병 빼고 베기

```python
while True:
    enemy = get_nearest_enemy()
    for e in get_enemies():
        if e.type == Enemy.Reflector:
            if e.distance(get_my_pos()) <= my_attack_range():
                enemy = e
    if enemy.type == Enemy.Reflector:
        continue
    if enemy.distance(get_my_pos()) <= my_attack_range():
        slash()
```

### 지네 앞 마디 베기

```python
while True:
    enemy = get_nearest_enemy()
    for e in get_enemies():
        if e.type == Enemy.Reflector:
            if e.distance(get_my_pos()) <= my_attack_range():
                enemy = e
    if enemy.type == Enemy.Reflector:
        continue
    if enemy.type == Enemy.Queue:
        enemy = enemy.front()
    if enemy.distance(get_my_pos()) <= my_attack_range():
        slash()
```

### 지네 앞 마디 막기

```python
while True:
    enemy = get_nearest_enemy()
    for e in get_enemies():
        if e.type == Enemy.Reflector:
            if e.distance(get_my_pos()) <= my_attack_range():
                enemy = e
    if enemy.type == Enemy.Reflector:
        continue
    if enemy.type == Enemy.Queue:
        enemy = enemy.front()
    if enemy.distance(get_my_pos()) <= my_attack_range():
        block()
```

### 사거리 안에서 막기

```python
while True:
    enemy = get_nearest_enemy()
    if enemy.distance(get_my_pos()) <= my_attack_range():
        block()
```

### 반사병 빼고 막기

```python
while True:
    enemy = get_nearest_enemy()
    for e in get_enemies():
        if e.type == Enemy.Reflector:
            if e.distance(get_my_pos()) <= my_attack_range():
                enemy = e
    if enemy.type == Enemy.Reflector:
        continue
    if enemy.distance(get_my_pos()) <= my_attack_range():
        block()
```

### 가까운 적 쏘기

```python
while True:
    enemy = get_nearest_enemy()
    shoot(enemy)
```

### 쓰러질 때까지 쏘기

```python
while True:
    enemy = get_nearest_enemy()
    while not enemy.is_dead():
        shoot(enemy)
```

### 사거리 벗어나면 놓기

```python
while True:
    enemy = get_nearest_enemy()
    while not enemy.is_dead():
        if enemy.distance(get_my_pos()) > my_attack_range():
            break
        shoot(enemy)
```

### 단단한 적만 쏘기

```python
while True:
    enemy = get_nearest_enemy()
    if enemy.type != Enemy.Tank:
        continue
    shoot(enemy)
```

### 앞에서부터 찾아 쏘기

```python
while True:
    for enemy in get_enemies():
        if enemy.type == Enemy.Reflector:
            if enemy.reflecting:
                continue
        if enemy.distance(get_my_pos()) <= my_attack_range():
            shoot(enemy)
```

### 큐 지네 쏘기

```python
while True:
    for enemy in get_enemies():
        target = enemy
        if enemy.type == Enemy.Queue:
            target = enemy.front()
        if target.type == Enemy.Reflector:
            if target.reflecting:
                continue
        if target.distance(get_my_pos()) > my_attack_range():
            continue
        shoot(target)
        break
```

### 큐·스택 지네 쏘기

```python
while True:
    for enemy in get_enemies():
        target = enemy
        if enemy.type == Enemy.Queue:
            target = enemy.front()
        if enemy.type == Enemy.Stack:
            target = enemy.top()
        if target.type == Enemy.Reflector:
            if target.reflecting:
                continue
        if target.distance(get_my_pos()) > my_attack_range():
            continue
        shoot(target)
        break
```

### 계속 막기

```python
while True:
    block()
```

### 지네 함수 부르기

```python
while True:
    shoot_centipede()
```

### 잎 함수 부르기

```python
while True:
    shoot_leaf()
```

### 지네 함수

```python
def shoot_centipede():
    for enemy in get_enemies():
        target = enemy
        if enemy.type == Enemy.Queue:
            target = enemy.front()
        if enemy.type == Enemy.Stack:
            target = enemy.top()
        if target.type == Enemy.Reflector:
            if target.reflecting:
                continue
        if target.distance(get_my_pos()) > my_attack_range():
            continue
        shoot(target)
        break
```

### 지네와 잎 함수

```python
def shoot_centipede():
    for enemy in get_enemies():
        target = enemy
        if enemy.type == Enemy.Queue:
            target = enemy.front()
        if enemy.type == Enemy.Stack:
            target = enemy.top()
        if target.type == Enemy.Reflector:
            if target.reflecting:
                continue
        if target.distance(get_my_pos()) > my_attack_range():
            continue
        shoot(target)
        break

def shoot_leaf():
    target = get_nearest_enemy()
    while target.left or target.right:
        if target.left:
            target = target.left
        else:
            target = target.right
    shoot(target)
```
