#!/bin/zsh
# Installerar (eller tar bort, med --uninstall) launchd-jobbet som kör
# daily-deploy.sh var 15:e minut mellan 08:03 och 11:48.

set -eu

LABEL="se.hbakesson.pinpall.daily-deploy"
PLIST="$HOME/Library/LaunchAgents/$LABEL.plist"
SCRIPT="${0:A:h}/daily-deploy.sh"
LOG="$HOME/Library/Logs/Pinpall-deploy.log"
DOMAIN="gui/$(id -u)"

launchctl bootout "$DOMAIN/$LABEL" 2>/dev/null || true

if [[ "${1:-}" == "--uninstall" ]]; then
    rm -f "$PLIST"
    echo "Borttaget: $LABEL"
    exit 0
fi

chmod +x "$SCRIPT"

# Samma morgonfönster som de andra Apple TV-apparna, två minuter isär (se daily-deploy.sh).
intervals=""
for hour in {8..11}; do
    for minute in 3 18 33 48; do
        intervals+="        <dict><key>Hour</key><integer>$hour</integer><key>Minute</key><integer>$minute</integer></dict>
"
    done
done

mkdir -p "${PLIST:h}"
cat > "$PLIST" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>Label</key>
    <string>$LABEL</string>
    <key>ProgramArguments</key>
    <array>
        <string>/bin/zsh</string>
        <string>$SCRIPT</string>
    </array>
    <key>StartCalendarInterval</key>
    <array>
$intervals    </array>
    <key>StandardOutPath</key>
    <string>$LOG</string>
    <key>StandardErrorPath</key>
    <string>$LOG</string>
</dict>
</plist>
EOF

plutil -lint "$PLIST" >/dev/null
launchctl bootstrap "$DOMAIN" "$PLIST"
echo "Installerat: $LABEL"
echo "Logg: $LOG"
