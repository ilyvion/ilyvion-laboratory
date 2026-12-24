#!/usr/bin/env bash
# Builds and runs the unit tests for each RimWorld version: on .NET for 1.7, and on Mono, in a
# container, for earlier versions, whose Unity runs mods on a fork of Mono.
#
# Usage: run.sh [--filter <text>] [--configuration <name>] [--no-dependencies] [<version>...]
#
# - --filter: Run only the tests whose full name contains <text>.
# - --configuration: The build configuration. Defaults to Debug.
# - --no-dependencies: Test the library as it was last built, without building it.
# - <version>: Defaults to every version in About/About.xml's <supportedVersions>.
#
# Environment:
# - OBJ_DIR: Folder, relative to each project, that holds intermediate output as <OBJ_DIR>/<version>.
# - CONTAINER_ENGINE: podman or docker. Defaults to podman if it is installed.
#
# Exits with 1 if a build or test failed for any version, and with 2 on a usage error.
set -euo pipefail

MONO_IMAGE=docker.io/library/mono:6.12
project_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
assembly=ilyvion.Laboratory.UnitTests

usage_error() {
    echo "$1" >&2
    exit 2
}

filter=
configuration=Debug
build_args=()
versions=()
while [[ $# -gt 0 ]]; do
    case $1 in
        --filter) filter=${2:?--filter needs a value} && shift ;;
        --configuration) configuration=${2:?--configuration needs a value} && shift ;;
        --no-dependencies) build_args+=(--property "BuildProjectReferences=false") ;;
        -*) usage_error "Unknown option: $1" ;;
        *) versions+=("$1") ;;
    esac
    shift
done

if [[ ${#versions[@]} -eq 0 ]]; then
    mapfile -t versions < <(
        python3 -c '
import sys, xml.etree.ElementTree as ET
for li in ET.parse(sys.argv[1]).getroot().findall("./supportedVersions/li"):
    print(li.text.strip())' "$project_dir/../../About/About.xml"
    )
fi

container_engine=${CONTAINER_ENGINE:-$(command -v podman || command -v docker || true)}

run_tests() {
    local version=$1
    if [[ $version == 1.7 ]]; then
        dotnet test --no-build --nologo --configuration "$configuration" \
            "${version_args[@]}" ${filter:+--filter "FullyQualifiedName~$filter"} \
            "$project_dir/$assembly.csproj"
    else
        if [[ -z $container_engine ]]; then
            echo "Running the tests for RimWorld $version needs podman or docker." >&2
            return 1
        fi
        "$container_engine" run --rm --security-opt label=disable \
            --volume "$project_dir/bin/$version:/tests:ro" "$MONO_IMAGE" \
            mono --debug /tests/xunit.console.exe "/tests/$assembly.dll" -noshadow -nologo \
            ${filter:+-method "*$filter*"}
    fi
}

failed=()
for version in "${versions[@]}"; do
    echo "=== RimWorld $version ==="
    version_args=(--property "RimWorldVersion=$version")
    if [[ -n ${OBJ_DIR:-} ]]; then
        version_args+=(--property "BaseIntermediateOutputPath=$OBJ_DIR/$version/")
    fi
    if ! dotnet build --nologo --verbosity quiet --configuration "$configuration" \
        "${version_args[@]}" "${build_args[@]}" "$project_dir/$assembly.csproj" ||
        ! run_tests "$version"; then
        failed+=("$version")
    fi
done

if [[ ${#failed[@]} -gt 0 ]]; then
    echo "Failed for RimWorld: ${failed[*]}" >&2
    exit 1
fi
echo "Passed for RimWorld: ${versions[*]}"
