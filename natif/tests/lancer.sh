# Lance plusieurs essais à la suite, même si l'un rate, et montre les ratés dans le résumé de GitHub : bash natif/tests/lancer.sh "essai 1" "essai 2"
Z="$PWD/natif/bin/Release/net10.0-windows10.0.19041.0/Zapcut.exe"; mal=0; j=$(mktemp)
for x in "$@"; do
  echo "::group::$x"; (cd "${DEPUIS:-.}" && timeout 400 "$Z" $x) > "$j" 2>&1; c=$?; cut -c1-600 "$j"; echo "::endgroup::"
  if [ $c != 0 ]; then mal=1; echo "::error::$x : code $c %0A$(grep -v '^OK' "$j" | tail -12 | cut -c1-300 | tr -d '\r' | sed ':a;N;$!ba;s/\n/%0A/g')"; fi
done; exit $mal
