# Assets

## package-x-generic

`package-x-generic.svg` is the archive icon of the
[Adwaita icon theme](https://gitlab.gnome.org/GNOME/adwaita-icon-theme) by the
GNOME Project (<https://www.gnome.org>), taken unchanged from its tag `51.0`
(`Adwaita/scalable/mimetypes/package-x-generic.svg`). The theme is licensed under
either the GNU LGPL v3 or the Creative Commons Attribution-Share Alike 3.0 United States
License. Benchmark Launcher takes it under the LGPL v3 and, as section 7 of the GPL v3
allows, conveys it under the GPL v3 in `LICENSE` at the repository root, without the
LGPL's additional permissions.

`package-x-generic.png` is rendered from it for the window, which doesn't draw SVG:

```sh
rsvg-convert -w 96 -h 96 package-x-generic.svg -o package-x-generic.png
```
