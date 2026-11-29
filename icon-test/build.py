#!/usr/bin/env python3
"""Builds the throwaway iOS icon test site (ticket #118). Never merged.

Writes SVG sources to img/src, renders 180px PNGs with rsvg-convert, and writes one
page per Home Screen icon to install. Serve this folder as a static site:
    python3 -m http.server 5010 --directory icon-test
"""
import pathlib
import subprocess

HERE = pathlib.Path(__file__).resolve().parent
SRC = HERE / "img" / "src"
IMG = HERE / "img"

RIBBON = "M15.995 9.772L7.46 5.413C4.96 4.143 2 5.953 2 8.753V16.733C2 19.533 4.96 21.353 7.46 20.073L8.149 19.721L5.31 27.084C5.08 27.671 5.69 28.237 6.26 27.979L8.52 26.965C8.88 26.806 9.3 26.965 9.46 27.323L10.45 29.579C10.7 30.155 11.53 30.135 11.76 29.549L15.99 18.571L20.22 29.549C20.45 30.135 21.28 30.155 21.53 29.579L22.52 27.323C22.68 26.965 23.1 26.806 23.46 26.965L25.72 27.979C26.29 28.237 26.9 27.671 26.67 27.084L23.828 19.715L24.53 20.073C27.03 21.353 29.99 19.533 29.99 16.733V8.753C29.99 5.953 27.03 4.143 24.53 5.413Z"
FOLD = "M12.18 17.667L7.45 20.083C5.09 21.293 2.3 19.723 2.02 17.173C2.3 14.623 5.08 13.053 7.45 14.263L12 16.586Z"


def bow(x, y, size):
    """The bow with its white edge, as in docs/assets/touch-icon.svg."""
    return f"""<svg x="{x}" y="{y}" width="{size}" height="{size}" viewBox="0 0 32 32" overflow="visible">
  <path d="{RIBBON}" fill="#FFFFFF" stroke="#FFFFFF" stroke-width="1.3" stroke-linejoin="round"/>
  <path d="{RIBBON}" fill="#3F6E8C"/>
  <path d="{FOLD}" fill="#1E1A16" fill-opacity=".3"/>
  <path d="{FOLD}" fill="#1E1A16" fill-opacity=".3" transform="translate(31.99 0) scale(-1 1)"/>
  <rect x="12" y="6" width="8" height="13" rx="2.2" fill="#1E1A16"/>
</svg>"""


def doc(body):
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="180" height="180" viewBox="0 0 180 180">\n{body}\n</svg>\n'


def letter_icon(ground, ink, letter, shape):
    # A big letter plus a shape, so the icon is told apart even if iOS recolors it.
    mark = (
        '<circle cx="150" cy="30" r="18" fill="{ink}"/>' if shape == "circle"
        else '<rect x="132" y="12" width="36" height="36" fill="{ink}"/>'
    ).format(ink=ink)
    return doc(
        f'<rect width="180" height="180" fill="{ground}"/>\n{mark}\n'
        f'<text x="90" y="150" font-family="DejaVu Sans, sans-serif" font-weight="bold" '
        f'font-size="140" text-anchor="middle" fill="{ink}">{letter}</text>'
    )


# The calibration grid: 4 x 4 cells of 45px; the bottom row's first two cells hold the bow.
SWATCHES = [
    ["#FFFFFF", "#9EB6C5", "#6D91A8", "#3F6E8C"],
    ["#1E1A16", "#000000", "#222222", "#444444"],
    ["#666666", "#888888", "#AAAAAA", "#CCCCCC"],
    [None, None, "#EEEEEE", "#C0392B"],
]


def swatch_icon():
    cells = []
    for r, row in enumerate(SWATCHES):
        for c, color in enumerate(row):
            if color:
                cells.append(f'<rect x="{c*45}" y="{r*45}" width="45" height="45" fill="{color}"/>')
    cells.append('<rect x="0" y="135" width="90" height="45" fill="#FFFFFF"/>')
    cells.append(bow(25, 136, 42))
    return doc("\n".join(cells))


def swatch_key():
    # A larger key with labels, shown on the page and kept for reading the screenshots.
    out = ['<svg xmlns="http://www.w3.org/2000/svg" width="480" height="480" viewBox="0 0 480 480">']
    for r, row in enumerate(SWATCHES):
        for c, color in enumerate(row):
            x, y = c * 120, r * 120
            if color:
                out.append(f'<rect x="{x}" y="{y}" width="120" height="120" fill="{color}" stroke="#999" stroke-width="1"/>')
                lum = int(color[1:3], 16) * .3 + int(color[3:5], 16) * .59 + int(color[5:7], 16) * .11
                fill = "#000" if lum > 140 else "#FFF"
                out.append(f'<text x="{x+60}" y="{y+66}" font-family="DejaVu Sans Mono, monospace" font-size="17" text-anchor="middle" fill="{fill}">{color}</text>')
    out.append('<rect x="0" y="360" width="240" height="120" fill="#FFFFFF" stroke="#999" stroke-width="1"/>')
    out.append(bow(64, 364, 112))
    out.append("</svg>")
    return "\n".join(out) + "\n"


def cloth_icon(checks):
    w = 180 / checks * 2  # one pattern tile holds two checks across
    return doc(f"""<defs>
  <pattern id="cloth" width="{w}" height="{w}" patternUnits="userSpaceOnUse">
    <rect width="{w/2}" height="{w}" fill="#3F6E8C" fill-opacity=".5"/>
    <rect width="{w}" height="{w/2}" fill="#3F6E8C" fill-opacity=".5"/>
  </pattern>
</defs>
<rect width="180" height="180" fill="#FFFFFF"/>
<rect width="180" height="180" fill="url(#cloth)"/>
{bow(15, 17, 150)}""")


ICONS = {
    "light": letter_icon("#F4C430", "#1E1A16", "L", "circle"),
    "dark": letter_icon("#3B1F6B", "#FFFFFF", "D", "square"),
    "swatch": swatch_icon(),
    "bow-white": doc('<rect width="180" height="180" fill="#FFFFFF"/>\n' + bow(15, 17, 150)),
    "bow-blue": doc('<rect width="180" height="180" fill="#3F6E8C"/>\n' + bow(15, 17, 150)),
    "current": cloth_icon(6),  # today's apple-touch-icon.png: six checks across
}

DARK = '(prefers-color-scheme: dark)'

# slug, Home Screen name, browser, when to install, the touch icon links in order, what it tests
PAGES = [
    ("s-media-a", "S Media A", "Safari", "light", [("light", None), ("dark", DARK)],
     "A plain touch icon, then a second one with <code>media=\"(prefers-color-scheme: dark)\"</code>."),
    ("s-media-b", "S Media B", "Safari", "light", [("dark", DARK), ("light", None)],
     "The same pair the other way round: the <code>media</code> one first."),
    ("c-media-a", "C Media A", "Chrome", "light", [("light", None), ("dark", DARK)],
     "As S Media A, installed from Chrome for iOS."),
    ("c-media-b", "C Media B", "Chrome", "light", [("dark", DARK), ("light", None)],
     "As S Media B, installed from Chrome for iOS."),
    ("sd-media-a", "SD Media A", "Safari", "dark", [("light", None), ("dark", DARK)],
     "As S Media A, but installed while the phone is in Dark Mode."),
    ("sd-media-b", "SD Media B", "Safari", "dark", [("dark", DARK), ("light", None)],
     "As S Media B, but installed while the phone is in Dark Mode."),
    ("swatch", "Swatch", "Safari", "light", [("swatch", None)],
     "The calibration grid: white, the two gingham blues, ribbon blue, ink, a gray ramp, the bow on its own, and a red control."),
    ("bow-white", "Bow white", "Safari", "light", [("bow-white", None)],
     "The bow on plain white (no cloth)."),
    ("bow-blue", "Bow blue", "Safari", "light", [("bow-blue", None)],
     "The bow on a ribbon-blue ground."),
    ("current", "Current", "Safari", "light", [("current", None)],
     "Today's touch icon (gingham, six checks across), as the control."),
]

STYLE = """body{font:17px/1.5 -apple-system,system-ui,sans-serif;margin:0 auto;padding:16px;max-width:40rem;color:#1E1A16;background:#fff}
h1{font-size:1.4rem;margin:.2em 0 .6em}h2{font-size:1.1rem;margin-top:1.6em}
img.icon{width:120px;height:120px;border-radius:26px;border:1px solid #ddd;margin-right:12px;vertical-align:middle}
.note{background:#F3F6F8;border-left:4px solid #3F6E8C;padding:.6em .9em}
table{border-collapse:collapse;width:100%}td,th{border-bottom:1px solid #ddd;padding:.4em;text-align:left;vertical-align:top}
code{font-size:.9em}
@media (prefers-color-scheme: dark){body{background:#111;color:#eee}.note{background:#1d2730}td,th{border-color:#333}}"""


def page(slug, name, browser, when, links, what):
    tags = "\n".join(
        f'<link rel="apple-touch-icon" sizes="180x180" href="../img/{icon}.png?for={slug}"'
        + (f' media="{media}"' if media else "") + ">"
        for icon, media in links
    )
    pictures = "".join(f'<img class="icon" src="../img/{icon}.png?for={slug}" alt="{icon}">' for icon, _ in links)
    mode = "Light" if when == "light" else "Dark"
    key = '<p><img src="../img/swatch-key.svg" alt="Swatch key" style="width:100%;max-width:360px"></p>' if slug == "swatch" else ""
    return f"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{name}</title>
<meta name="apple-mobile-web-app-title" content="{name}">
<meta name="color-scheme" content="light dark">
{tags}
<style>{STYLE}</style>
</head>
<body>
<p><a href="../">All tests</a></p>
<h1>{name}</h1>
<p class="note">Install this one from <strong>{browser}</strong> with the phone in <strong>{mode}</strong> Mode: Share, then Add to Home Screen. Keep the name <strong>{name}</strong>.</p>
<p>{what}</p>
<p>{pictures}</p>
{key}
<p>The touch icon links on this page, in order:</p>
<pre>{tags.replace("<", "&lt;")}</pre>
</body>
</html>
"""


def index():
    rows = "\n".join(
        f'<tr><td><a href="{slug}/">{name}</a></td><td>{browser}</td><td>{"Light" if when == "light" else "Dark"}</td></tr>'
        for slug, name, browser, when, _, _ in PAGES
    )
    return f"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>iOS icon test</title>
<meta name="color-scheme" content="light dark">
<style>{STYLE}</style>
</head>
<body>
<h1>iOS icon test</h1>
<p>A throwaway page for the ticket "Test the installed icon in iOS dark mode on an iPhone". Each link below is a page to add to the Home Screen. It installs as its own icon.</p>

<h2>1. Install, in this order</h2>
<table>
<tr><th>Page</th><th>From</th><th>Phone in</th></tr>
{rows}
</table>
<p>Do every <strong>Light</strong> row first, with the Home Screen icons on Default. Then switch the phone to Dark Mode (Control Center or Settings, Display &amp; Brightness) and add the two <strong>SD</strong> pages. Put all ten icons on one Home Screen page.</p>

<h2>2. Screenshot the Home Screen page in each look</h2>
<p>Touch and hold the Home Screen, tap Edit, then Customize. Take one screenshot of the page with all ten icons in each of these:</p>
<ol>
<li><strong>Light:</strong> icons Default (or Light), phone in Light Mode.</li>
<li><strong>Dark:</strong> icons set to Dark.</li>
<li><strong>Automatic in the dark:</strong> icons set to Automatic (if iOS 26 offers it), phone in Dark Mode.</li>
<li><strong>Automatic in the light:</strong> the same, phone in Light Mode.</li>
<li><strong>Tinted:</strong> icons Tinted, keeping iOS's suggested tint. Note the tint, and whether it's tinted light or dark.</li>
<li><strong>Clear</strong> (optional): icons Clear.</li>
</ol>
<p>Note each screenshot's look in its file name or in the ticket.</p>

<h2>3. Reinstall</h2>
<ol>
<li>Remove <strong>Swatch</strong> and <strong>S Media A</strong> from the Home Screen.</li>
<li>With the icons on Dark and the phone in Dark Mode, add both again from Safari.</li>
<li>Screenshot in Dark, then switch back to Light and screenshot again.</li>
<li>Optional: restart the phone and take one more Dark screenshot.</li>
</ol>

<h2>4. Also note</h2>
<ul>
<li>The iOS version (Settings, General, About).</li>
<li>The icon shown in Safari's Add to Home Screen sheet for each Media page: L (yellow) or D (purple).</li>
<li>Whether Settings or the App Library show a different icon from the Home Screen.</li>
</ul>
<p>The test icons: <img src="img/light.png" alt="L" style="width:48px;vertical-align:middle"> plain, <img src="img/dark.png" alt="D" style="width:48px;vertical-align:middle"> the <code>media</code> one.</p>
</body>
</html>
"""


def main():
    SRC.mkdir(parents=True, exist_ok=True)
    for name, svg in ICONS.items():
        src = SRC / f"{name}.svg"
        src.write_text(svg)
        subprocess.run(["rsvg-convert", "-w", "180", "-h", "180", "-b", "white" if name != "dark" else "#3B1F6B",
                        "-o", str(IMG / f"{name}.png"), str(src)], check=True)
    (IMG / "swatch-key.svg").write_text(swatch_key())
    for p in PAGES:
        d = HERE / p[0]
        d.mkdir(exist_ok=True)
        (d / "index.html").write_text(page(*p))
    (HERE / "index.html").write_text(index())


if __name__ == "__main__":
    main()
