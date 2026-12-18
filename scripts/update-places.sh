#!/usr/bin/env bash
# Rebuilds src/JobTrail.Infrastructure/Places/places-de.tsv from GeoNames (https://www.geonames.org, CC BY 4.0).
# Columns: name, state code (GeoNames admin1, 01-16), latitude, longitude, population, other names separated by "|"
# (ASCII name, and for places with at least 50,000 inhabitants their Latin-script alternate names, e.g. "Cologne").
# Usage, from the repository root: scripts/update-places.sh
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
target="$root/src/JobTrail.Infrastructure/Places/places-de.tsv"
mkdir -p "$(dirname "$target")"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

curl -sSfL -o "$work/cities500.zip" https://download.geonames.org/export/dump/cities500.zip
unzip -q -o "$work/cities500.zip" -d "$work"

# cities500.txt: 2 name, 3 asciiname, 4 alternatenames, 5 lat, 6 lon, 9 country, 11 admin1, 15 population
awk -F'\t' 'BEGIN { OFS = "\t" }
  $9 == "DE" && $11 ~ /^[0-9][0-9]$/ {
    others = ($3 != $2) ? $3 : ""
    if ($15 + 0 >= 50000) {
      n = split($4, alt, ",")
      for (i = 1; i <= n; i++) {
        if (alt[i] ~ /^[A-Za-zÄÖÜäöüß .()-]+$/ && length(alt[i]) > 3 && alt[i] != $2 && alt[i] != $3) {
          others = others (others == "" ? "" : "|") alt[i]
        }
      }
    }
    print $2, $11, $5, $6, $15 + 0, others
  }' "$work/cities500.txt" | LC_ALL=C sort -t$'\t' -k1,1 -k5,5nr > "$target"

echo "$(wc -l < "$target") places written to $target"
