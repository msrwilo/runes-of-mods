"""Lector de solo lectura del formato .fdb de Runes of Magic (segun cFilePackage.cpp / cFileObj.cpp).
Uso: python fdb_lista.py <archivo.fdb> [salida.csv]
"""
import struct, sys, csv, collections

FMT = {0: 'NORMAL', 1: 'RLE', 2: 'LZO', 3: 'ZLIB', 4: 'RDT'}


def leer_indice(ruta):
    with open(ruta, 'rb') as f:
        magic, count = struct.unpack('<II', f.read(8))
        hdr = [struct.unpack('<IQI', f.read(16)) for _ in range(count)]
        lens = struct.unpack('<%di' % count, f.read(4 * count))
        (tsize,) = struct.unpack('<i', f.read(4))
        text = f.read(tsize)
        pos = 0
        out = []
        for i in range(count):
            name = text[pos:pos + lens[i]].decode('cp950', 'replace')
            pos += lens[i] + 1
            out.append((name, hdr[i][0], hdr[i][1], hdr[i][2]))
        return hex(magic), out


def leer_cabecera(f, off):
    f.seek(off)
    (size,) = struct.unpack('<i', f.read(4))
    ftype, cfmt, dsize, csize, ftime, ln = struct.unpack('<IIiiQi', f.read(28))
    name = f.read(ln).split(b'\0')[0].decode('cp950', 'replace')
    return dict(size=size, type=ftype, fmt=cfmt, dsize=dsize, csize=csize, name=name, dataoff=f.tell())


if __name__ == '__main__':
    ruta = sys.argv[1]
    magic, idx = leer_indice(ruta)
    print('magic', magic, 'entradas', len(idx))
    filas = []
    with open(ruta, 'rb') as f:
        for name, t, ft, off in idx:
            h = leer_cabecera(f, off)
            filas.append([name, t, FMT.get(h['fmt'], h['fmt']), h['dsize'], h['csize'], off])
    print(collections.Counter(r[2] for r in filas))
    if len(sys.argv) > 2:
        with open(sys.argv[2], 'w', newline='', encoding='utf-8') as o:
            w = csv.writer(o)
            w.writerow(['nombre', 'tipo', 'compresion', 'tam', 'tam_comprimido', 'offset'])
            w.writerows(filas)
    for r in filas[:15]:
        print(r)
