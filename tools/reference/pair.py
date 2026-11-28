import re,sys,json
h=open(sys.argv[1]).read(); d=open(sys.argv[2]).read()
out={}
for m in re.finditer(r'const (daPy_HIO_\w+_c1) \w+::m = \{(.*?)\};',d,re.S):
    name=m.group(1); vals=[v.strip() for v in m.group(2).replace('\n',' ').split(',') if v.strip()]
    sm=re.search(r'class '+name+r'\s*\{(.*?)\n\};',h,re.S) or re.search(r'struct '+name+r'\s*\{(.*?)\n\};',h,re.S)
    if not sm: out[name]={'_unpaired':vals}; continue
    fields=[]
    for line in sm.group(1).split('\n'):
        f=re.match(r'\s*/\*\s*(0x[0-9A-Fa-f]+)\s*\*/\s*([\w:]+)\s+(\w+)(\[\d+\])?;\s*(//.*)?',line)
        if f: fields.append((f.group(2),f.group(3),(f.group(5) or '').strip('/ ')))
    out[name]=[(fn,t,v,c) for (t,fn,c),v in zip(fields,vals)]
    if len(fields)!=len(vals): out[name].append(('_MISMATCH',len(fields),len(vals),''))
for k,v in out.items():
    print('##',k)
    if isinstance(v,dict): print(v); continue
    for r in v: print('  ',*r)
