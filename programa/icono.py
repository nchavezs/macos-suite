"""El icono de Glasello: una G de vidrio cuya barra es el Dock. Lo usa compilar.py."""
import math

from PIL import Image, ImageChops, ImageDraw, ImageFilter

VIDRIO = (112, 206, 178)  # el verde del canto de un vidrio


def degradado(n, a, b):
    k = Image.linear_gradient("L").resize((2 * n, 2 * n)).rotate(45, resample=Image.BICUBIC).crop((n // 2, n // 2, n // 2 + n, n // 2 + n))
    menor, mayor = k.getextrema()
    k = k.point(lambda v: (v - menor) * 255 // max(1, mayor - menor))
    return Image.composite(Image.new("RGBA", (n, n), b), Image.new("RGBA", (n, n), a), k)


def placa(n, m):
    f = Image.new("L", (n, n))
    ImageDraw.Draw(f).rounded_rectangle([m, m, n - m - 1, n - m - 1], int((n - 2 * m) * 0.235), fill=255)
    return f


def dibujar(n=1024, grosor=0.094, radio=0.268, margen=0.055):
    """En los tamaños pequeños, el trazo es más grueso y casi no hay margen."""
    m, c, w, r = int(n * margen), n / 2, grosor * n, radio * n - grosor * n / 2
    vacio = Image.new("RGBA", (n, n))
    forma, todo = placa(n, m), degradado(n, (58, 69, 71, 255), (19, 23, 25, 255))
    aro, barra = Image.new("L", (n, n)), Image.new("L", (n, n))
    d = ImageDraw.Draw(aro)
    for paso in range(1600):  # un punto redondo que recorre el trazo: los extremos quedan redondos
        a = math.radians(314 * paso / 1599)
        x, y = c + r * math.cos(a), c + r * math.sin(a)
        d.ellipse([x - w / 2, y - w / 2, x + w / 2, y + w / 2], fill=255)
    ImageDraw.Draw(barra).rounded_rectangle([c - w * 0.15, c - w / 2, c + r + w / 2, c + w / 2], w / 2, fill=255)
    sombra = vacio.copy()
    sombra.putalpha(ImageChops.offset(barra, 0, int(n * 0.012)).filter(ImageFilter.GaussianBlur(n * 0.018)).point(lambda v: v * 120 // 255))
    todo.paste(degradado(n, (244, 250, 248, 255), VIDRIO + (255,)), (0, 0), aro)
    todo = Image.alpha_composite(todo, Image.composite(sombra, vacio, aro))
    todo.paste((255, 255, 255, 255), (0, 0), barra)
    canto = ImageChops.subtract(forma, placa(n, m + max(1, int(n * 0.006))))  # la luz, arriba a la izquierda, que se apaga
    todo = Image.alpha_composite(todo, Image.composite(degradado(n, (255, 255, 255, 130), (255, 255, 255, 10)), vacio, canto))
    todo.putalpha(forma)
    return todo


def guardar(carpeta):
    grande, chico = dibujar(), dibujar(grosor=0.145, radio=0.325, margen=0.02)
    grande.resize((512, 512), Image.LANCZOS).save(carpeta / "icono.png")
    capas = [(chico if s <= 32 else grande).resize((s, s), Image.LANCZOS) for s in (256, 128, 64, 48, 40, 32, 24, 20, 16)]
    capas[0].save(carpeta / "icono.ico", sizes=[c.size for c in capas], append_images=capas[1:])


if __name__ == "__main__":
    from pathlib import Path
    guardar(Path(__file__).resolve().parent / "salida")
