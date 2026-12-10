"""Lector y escritor de data\\string_XX.db (segun ObjectDataClass.cpp:1449): cadena de registros
[clave: 64 bytes con relleno de ceros][int32 largo][texto con \\0 final]. Sin encabezado.
Dentro del texto, '\\n' (dos caracteres) es salto de linea y '\\32' es espacio.
"""
import struct


def leer(datos):
    regs, p, n = [], 0, len(datos)
    while p < n:
        if p + 68 > n:
            raise ValueError('registro cortado en %d' % p)
        clave = datos[p:p + 64]
        (largo,) = struct.unpack_from('<i', datos, p + 64)
        if largo < 0 or p + 68 + largo > n:
            raise ValueError('largo imposible %d en %d' % (largo, p))
        regs.append((clave, datos[p + 68:p + 68 + largo]))
        p += 68 + largo
    return regs


def escribir(regs):
    return b''.join(c + struct.pack('<i', len(t)) + t for c, t in regs)


def nombre(clave):
    return clave.split(b'\0')[0].decode('latin1')


def nuevo(clave_txt, texto, codif):
    c = clave_txt.encode('ascii')
    assert len(c) < 64
    return c.ljust(64, b'\0'), texto.encode(codif) + b'\0'
