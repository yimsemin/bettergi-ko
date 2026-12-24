# 앱 아이콘(logo-source.png)을 logo.png 와 logo.ico 로 바꾼다.
# 실행: uv run --no-project --with pillow branding/make-logo.py
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw

here = Path(__file__).parent
source = Image.open(here / "logo-source.png").convert("RGBA")
# 32 이하에서는 얼굴만 크게 자르고 모서리를 둥글려 알아보기 쉽게 한다. 그림을 바꾸면 이 자리도 고친다.
face = source.crop((245, 10, 985, 750))
corners = Image.new("L", face.size, 0)
ImageDraw.Draw(corners).rounded_rectangle((0, 0, face.width - 1, face.height - 1), radius=230, fill=255)
face.putalpha(ImageChops.multiply(face.getchannel("A"), corners))


def render(size):
    return (source if size > 32 else face).resize((size, size), Image.LANCZOS)


render(400).save(here / "logo.png", optimize=True)
sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
images = [render(size) for size in sizes]
images[-1].save(here / "logo.ico", sizes=[(size, size) for size in sizes], append_images=images[:-1])
