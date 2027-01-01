#!/usr/bin/env python3
"""The engine lays its pictures into the app as they are; here they are packed like everything else (some 45 MB less, nothing lost). squeeze.py <in.apk> <out.apk>   then zipalign and sign again (build_apk.sh does)"""
import sys, zipfile, zlib
a = zipfile.ZipFile(sys.argv[1]); b = zipfile.ZipFile(sys.argv[2], 'w')
for i in a.infolist():
    if i.filename.startswith('META-INF/'): continue
    d = a.read(i); z = zipfile.ZipInfo(i.filename, (1981, 1, 1, 1, 1, 2)); z.external_attr = i.external_attr; z.compress_type = i.compress_type
    if i.compress_type == 0 and i.filename.endswith('.ctex') and len(zlib.compress(d, 6)) < len(d) * .93: z.compress_type = 8
    b.writestr(z, d, compresslevel=9 if z.compress_type else None)
b.close()
