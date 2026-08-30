# -*- coding: utf-8 -*-
# 喜加一助手 app.ico（16~256 多尺寸）
# 设计：Lucide "gift" 线性图形（ISC 协议）白描边 + 玫瑰→橙 渐变圆角方块
from PIL import Image, ImageDraw

ROSE = (244, 63, 94)     # #F43F5E 左上
ORANGE = (251, 146, 60)  # #FB923C 右下
WHITE = (255, 255, 255)
STROKE = 2.0             # Lucide 默认 2/24


def quad(p0, c, p1, n=18):
    return [((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * c[0] + t ** 2 * p1[0],
             (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * c[1] + t ** 2 * p1[1])
            for t in [i / float(n) for i in range(n + 1)]]


def polyline(pts, d, k, w):
    pts = [(x * k, y * k) for x, y in pts]
    d.line(pts, fill=WHITE + (255,), width=int(round(w)), joint="curve")
    cap = w / 2.0
    for ex, ey in (pts[0], pts[-1]):
        d.ellipse([ex - cap, ey - cap, ex + cap, ey + cap], fill=WHITE + (255,))


def render(size):
    S = 8
    px = size * S
    img = Image.new("RGBA", (px, px), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    k = px / 24.0
    w = STROKE * k

    # 对角渐变圆角方块
    grad = Image.new("RGBA", (px, px))
    gd = ImageDraw.Draw(grad)
    step = max(1, px // 128)
    for y in range(px):
        ty = y / (2.0 * px)
        for x in range(0, px, step):
            t = x / (2.0 * px) + ty
            r = int(ROSE[0] + (ORANGE[0] - ROSE[0]) * t)
            g = int(ROSE[1] + (ORANGE[1] - ROSE[1]) * t)
            b = int(ROSE[2] + (ORANGE[2] - ROSE[2]) * t)
            gd.rectangle([x, y, min(x + step, px) - 1, y], fill=(r, g, b, 255))
    mask = Image.new("L", (px, px), 0)
    md = ImageDraw.Draw(mask)
    md.rounded_rectangle([1 * k, 1 * k, 23 * k, 23 * k], radius=7.875 * k, fill=255)
    img.paste(grad, (0, 0), mask)

    # 礼物盒（Lucide gift）：缎带横带 + 竖带 + 盒身 + 蝴蝶结
    d.rounded_rectangle([3 * k, 8 * k, 21 * k, 12 * k], radius=1 * k,
                        outline=WHITE + (255,), width=int(round(w)))
    polyline([(12, 8), (12, 21)], d, k, w)
    box = [(19, 12), (19, 19)]
    box += quad((19, 19), (19, 21), (17, 21), 8)[1:]
    box += [(7, 21)]
    box += quad((7, 21), (5, 21), (5, 19), 8)[1:]
    box += [(5, 12)]
    polyline(box, d, k, w)
    # 蝴蝶结：两侧小圈 + 内弧
    d.ellipse([5 * k, 3 * k, 10 * k, 8 * k], outline=WHITE + (255,), width=int(round(w)))
    d.ellipse([14 * k, 3 * k, 19 * k, 8 * k], outline=WHITE + (255,), width=int(round(w)))
    polyline(quad((7.5, 3), (8.6, 6.9), (12, 8))[1:-1], d, k, w)
    polyline(quad((16.5, 3), (15.4, 6.9), (12, 8))[1:-1], d, k, w)

    return img.resize((size, size), Image.LANCZOS)


base = render(256)
base.save("app.ico", format="ICO",
          sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
base.save("app_preview.png")
print("app.ico written")
