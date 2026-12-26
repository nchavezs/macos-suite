"""El icono de Glasello: un sol que se desenfoca tras un Dock de vidrio. Lo usa compilar.py."""
from PIL import Image, ImageChops, ImageDraw, ImageFilter

FONDO, SOL = ((31, 163, 132), (7, 86, 75)), ((255, 208, 122), (255, 122, 69))


def vertical(n, arriba, abajo, y0=0, y1=None):
    """Degradado de y0 a y1; fuera de ahí, el color del extremo."""
    y1 = n if y1 is None else y1
    tira = Image.new("RGBA", (1, n))
    for y in range(n):
        t = min(1, max(0, (y - y0) / (y1 - y0)))
        tira.putpixel((0, y), tuple(round(a + (b - a) * t) for a, b in zip(arriba, abajo)))
    return tira.resize((n, n))


def forma(n, caja, radio):
    f = Image.new("L", (n, n))
    ImageDraw.Draw(f).rounded_rectangle([round(v * n) for v in caja], round(radio * n), fill=255)
    return f


def poner(todo, capa, mascara):
    capa = capa.copy()
    capa.putalpha(ImageChops.multiply(capa.getchannel("A"), mascara))
    return Image.alpha_composite(todo, capa)


def canto(n, caja, radio, grosor, luz):
    """La luz en el borde: fuerte arriba a la izquierda, se apaga y vuelve un poco abajo a la derecha."""
    x0, y0, x1, y1 = caja
    aro = ImageChops.subtract(forma(n, caja, radio), forma(n, (x0 + grosor, y0 + grosor, x1 - grosor, y1 - grosor), radio - grosor))
    m = 64
    k = Image.new("L", (m, m))
    for y in range(m):
        for x in range(m):
            t = min(1, max(0, ((x / m - x0) / (x1 - x0) + (y / m - y0) / (y1 - y0)) / 2))
            k.putpixel((x, y), round(255 * luz * (0.95 - 1.78 * t if t < 0.45 else 0.15 + 0.64 * (t - 0.45))))
    return ImageChops.multiply(aro, k.resize((n, n), Image.BICUBIC))


def dibujar(chico=False, n=1024):
    """En los tamaños pequeños todo es más grande y el vidrio, más claro: si no, no se distingue."""
    m = 0.015 if chico else 0.04
    placa, radio = (m, m, 1 - m, 1 - m), 0.22
    sx, sy, r = (0.5, 0.44, 0.31) if chico else (0.5, 0.455, 0.25)
    dock = (0.1, 0.54, 0.9, 0.83) if chico else (0.148, 0.516, 0.852, 0.758)
    alto = (dock[3] - dock[1]) / 2
    blanco, llena = Image.new("RGBA", (n, n), (255, 255, 255, 255)), Image.new("L", (n, n), 255)
    fondo = vertical(n, FONDO[0] + (255,), FONDO[1] + (255,))
    sol = vertical(n, SOL[0] + (255,), SOL[1] + (255,), round((sy - r) * n), round((sy + r) * n))
    disco = lambda cy, radio: forma(n, (sx - radio, cy - radio, sx + radio, cy + radio), radio)

    todo = poner(fondo, sol, disco(sy, r))
    sombra = forma(n, (dock[0] + 0.012, dock[1] + 0.04, dock[2] - 0.012, dock[3] + 0.03), alto).filter(ImageFilter.GaussianBlur(n * 0.027))
    todo = poner(todo, Image.new("RGBA", (n, n), (2, 50, 43, 115)), sombra)
    # Lo de detrás del vidrio, desenfocado y algo mayor, como a través de una lente.
    detras = poner(fondo, sol, disco(sy + 0.03, r * 1.09).filter(ImageFilter.GaussianBlur(n * (0.022 if chico else 0.039))))
    velo = vertical(n, (255, 255, 255, 150 if chico else 107), (255, 255, 255, 95 if chico else 51), round(dock[1] * n), round(dock[3] * n))
    todo = poner(todo, Image.alpha_composite(detras, velo), forma(n, dock, alto))
    todo = poner(todo, blanco, canto(n, dock, alto, 0.016 if chico else 0.008, 1))
    todo = poner(todo, blanco, canto(n, placa, radio, 0.005, 0.45))
    todo.putalpha(ImageChops.multiply(llena, forma(n, placa, radio)))
    return todo


def guardar(carpeta):
    grande, chico = dibujar(), dibujar(chico=True)
    grande.resize((512, 512), Image.LANCZOS).save(carpeta / "icono.png")
    capas = [(chico if s <= 32 else grande).resize((s, s), Image.LANCZOS) for s in (256, 128, 64, 48, 40, 32, 24, 20, 16)]
    capas[0].save(carpeta / "icono.ico", sizes=[c.size for c in capas], append_images=capas[1:])


if __name__ == "__main__":
    from pathlib import Path
    guardar(Path(__file__).resolve().parent / "salida")
