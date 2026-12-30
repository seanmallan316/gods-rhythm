"""Lets GDScript be written tightly: a one-line 'if x: a; b' that goes on in deeper lines below is opened up. fold.py files..."""
import sys, re
KW = re.compile(r'(?:"[\w+ ]*"(?:, "[\w+ ]*")*:|_:)|(?:static func|func|if|elif|else|for|while|match)\b')
def split_top(s, ch):
    d = 0; q = None; o = []; b = 0; i = 0
    while i < len(s):
        c = s[i]
        if q: 
            if c == '\\': i += 1
            elif c == q: q = None
        elif c in '"\'': q = c
        elif c == '#': break
        elif c in '([{': d += 1
        elif c in ')]}': d -= 1
        elif c == ch and d == 0 and s[i:i+2] != ':=' and not (ch == ':' and s[i+1:i+2] == '='): o.append(i)
        i += 1
    return o
def body_at(s):   # where the body of a leading compound begins
    for i in split_top(s, ':'):
        r = s[i+1:]
        if re.match(r'^(for \w+)$', s[:i]): continue          # typed loop variable
        if s[:i].startswith('for ') and ' in ' not in s[:i]: continue
        return i
    return -1
def run(f):
    L = open(f).read().split('\n'); ch = True; n = 0
    while ch:
        ch = False
        for k, l in enumerate(L[:-1]):
            if not l.strip() or l.strip().startswith('#'): continue
            j = k + 1
            while j < len(L) and (not L[j].strip() or L[j].strip().startswith('#')): j += 1
            if j >= len(L): break
            a, b = len(l) - len(l.lstrip('\t')), len(L[j]) - len(L[j].lstrip('\t')); s = l.strip()
            if b == a and re.match(r'(else|elif)\b', L[j].strip()) and not re.match(r'(if|elif|for|while)\b', s):
                for p in split_top(s, ';'):
                    if s[p+1:].strip().startswith('if '): L[k:k+1] = ['\t' * a + s[:p], '\t' * a + s[p+1:].strip()]; ch = True; n += 1; break
                if ch: break
            if b == a and re.match(r'(else|elif)\b', L[j].strip()) and re.match(r'(if|elif)\b', s):   # a second 'if' inside would steal the 'else'
                i = body_at(s)
                if i > 0 and re.search(r'(^|;\s*)(if|for|while) ', s[i+1:].strip()): L[k:k+1] = ['\t' * a + s[:i+1], '\t' * (a + 1) + s[i+1:].strip()]; ch = True; n += 1; break
            if b <= a: continue
            if split_top(l, '#') or l.count('(') != l.count(')') and s.endswith(('[', '(', ',')): continue
            code = s
            if code.endswith(':') and KW.match(code):   # two openings on one line: what follows belongs to the inner one
                i = body_at(code)
                if i < 0 or i == len(code) - 1: continue
                e = k + 1
                while e < len(L) and (not L[e].strip() or len(L[e]) - len(L[e].lstrip('\t')) > a): L[e] = '\t' + L[e] if L[e].strip() else L[e]; e += 1
                L[k:k+1] = ['\t' * a + code[:i+1], '\t' * (a + 1) + code[i+1:].strip()]; ch = True; n += 1; break
            if KW.match(code):
                i = body_at(code)
                if i < 0 or not code[i+1:].strip() or code[i+1:].strip().startswith('#'): continue
                L[k:k+1] = ['\t' * a + code[:i+1], '\t' * (a + 1) + code[i+1:].strip()]; ch = True; n += 1; break
            c = split_top(code, ';'); done = False
            for p in c:
                if KW.match(code[p+1:].strip()): L[k:k+1] = ['\t' * a + code[:p], '\t' * a + code[p+1:].strip()]; ch = done = True; n += 1; break
            if done: break
    open(f, 'w').write('\n'.join(L)); return n
for f in sys.argv[1:]: n = run(f); print(f, n) if n else None
