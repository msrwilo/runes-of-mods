"""Compara archivos sueltos de Resource contra su copia dentro de uno o varios .fdb (solo lectura).
Uso: python fdb_compara.py <Resource> <subcarpeta> <salida.csv> <fdb1> [fdb2 ...]
Estados: IGUAL, DISTINTO, SOLO_SUELTO (no esta en el fdb), ERROR.
"""
import os, sys, csv, zlib, hashlib, struct, collections
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from fdb_lista import leer_indice, leer_cabecera


def contenido(f, off):
    h = leer_cabecera(f, off)
    f.seek(h['dataoff'])
    if h['type'] != 1:
        return None, h  # imagen: cabecera distinta, no se compara aqui
    if h['fmt'] == 0:
        return f.read(h['dsize']), h
    if h['fmt'] == 3:
        return zlib.decompress(f.read(h['csize'])), h
    return None, h


def main():
    res, sub, salida, fdbs = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4:]
    indice = {}
    for fd in fdbs:
        _, idx = leer_indice(fd)
        for name, t, ft, off in idx:
            indice[name.lower().replace('/', '\\')] = (fd, off)
    base = os.path.join(res, sub)
    filas, cuenta = [], collections.Counter()
    abiertos = {}
    for raiz, _, archivos in os.walk(base):
        for a in archivos:
            p = os.path.join(raiz, a)
            clave = os.path.relpath(p, res).lower()
            suelto = open(p, 'rb').read()
            if clave not in indice:
                estado, extra = 'SOLO_SUELTO', ''
            else:
                fd, off = indice[clave]
                f = abiertos.setdefault(fd, open(fd, 'rb'))
                try:
                    dentro, h = contenido(f, off)
                    if dentro is None:
                        estado, extra = 'NO_COMPARADO', 'tipo %s fmt %s' % (h['type'], h['fmt'])
                    elif dentro == suelto:
                        estado, extra = 'IGUAL', ''
                    else:
                        estado, extra = 'DISTINTO', 'fdb %d bytes' % len(dentro)
                except Exception as e:
                    estado, extra = 'ERROR', str(e)
            cuenta[estado] += 1
            filas.append([clave, len(suelto), estado, extra])
    with open(salida, 'w', newline='', encoding='utf-8') as o:
        w = csv.writer(o)
        w.writerow(['archivo', 'bytes', 'estado', 'nota'])
        w.writerows(sorted(filas))
    en_fdb_con_prefijo = sum(1 for k in indice if k.startswith(sub.lower() + '\\'))
    print(dict(cuenta), '| en el fdb con ese prefijo:', en_fdb_con_prefijo)


if __name__ == '__main__':
    main()
