#!/usr/bin/env bash
# Adds XIV Benchmark Launcher to the application menu of the current user, pointing at the
# xiv-benchmark-launcher executable next to this script. Run it again after moving the folder.
# --uninstall removes the menu entry and icons; the launcher's settings and data stay.
set -euo pipefail

app_id=io.github.sunnie_sunday.BenchmarkLauncher
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)

# The XDG data folder, ignoring a relative value as the spec requires
data=${XDG_DATA_HOME:-}
[[ $data == /* ]] || data=$HOME/.local/share
desktop_file=$data/applications/$app_id.desktop
icons=$data/icons/hicolor
sizes=(16x16 24x24 32x32 48x48 64x64 128x128 256x256)

refresh() {
	if command -v update-desktop-database >/dev/null; then
		update-desktop-database "$data/applications" || true
	fi
	# Only refresh an icon cache that already exists: a new one would go stale when other
	# software adds icons without updating it
	if [[ -f $icons/icon-theme.cache ]] && command -v gtk-update-icon-cache >/dev/null; then
		gtk-update-icon-cache --quiet --ignore-theme-index "$icons" || true
	fi
}

if [[ ${1:-} == --uninstall ]]; then
	rm -f "$desktop_file"
	for size in "${sizes[@]}"; do
		rm -f "$icons/$size/apps/$app_id.png"
	done
	refresh
	echo "Removed XIV Benchmark Launcher from the application menu."
	exit 0
elif [[ $# -gt 0 ]]; then
	echo "Usage: $0 [--uninstall]" >&2
	exit 2
fi

executable=$here/xiv-benchmark-launcher
if [[ ! -x $executable ]]; then
	echo "No xiv-benchmark-launcher executable next to $0." >&2
	exit 1
fi

# These need escaping in a desktop entry's Exec line; simpler to refuse them
if [[ $executable == *[\"\`\$\\%]* ]]; then
	echo "Move the folder to a path without \" \` \$ \\ or % first: $here" >&2
	exit 1
fi

mkdir -p "$(dirname "$desktop_file")"
while IFS= read -r line; do
	case $line in
		TryExec=*) echo "TryExec=$executable" ;;
		Exec=*) echo "Exec=\"$executable\"" ;;
		*) echo "$line" ;;
	esac
done <"$here/share/applications/$app_id.desktop" >"$desktop_file"

for size in "${sizes[@]}"; do
	install -D -m 644 "$here/share/icons/hicolor/$size/apps/$app_id.png" \
		"$icons/$size/apps/$app_id.png"
done

refresh
echo "Added XIV Benchmark Launcher to the application menu, running $executable."
