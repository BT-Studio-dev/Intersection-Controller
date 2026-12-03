#!/bin/sh
set -eu
cd "$(dirname "$0")"

if ! command -v javac >/dev/null 2>&1 || ! command -v jar >/dev/null 2>&1; then
    echo "A JDK (Java 8 or newer) is required to build this project." >&2
    exit 1
fi

rm -rf build/classes
mkdir -p build/classes release
find src/main/java -name '*.java' | sort > build/sources.txt
javac -encoding UTF-8 -source 1.8 -target 1.8 -Xlint:-options \
    -d build/classes @build/sources.txt
cp -R src/main/resources/. build/classes/
jar cfe release/IntersectionController.jar intersection.controller.IntersectionController \
    -C build/classes .
printf '\nBuilt release/IntersectionController.jar\n'
printf 'Run checks with: java -jar release/IntersectionController.jar --verify\n'
