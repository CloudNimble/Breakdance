#!/usr/bin/env bash
# Run the Breakdance test suite inside WSL (or any Linux or macOS shell) from a Linux-filesystem clone.
# Invoked by scripts/test-wsl.ps1, or directly from that clone:
#   bash scripts/test-wsl.sh
#   bash scripts/test-wsl.sh --coverage
#   bash scripts/test-wsl.sh --project CloudNimble.Breakdance.Tests.Assemblies
set -euo pipefail

configuration='Release'
coverage=0
only_project=''

while [[ $# -gt 0 ]]
do
	case "$1" in
		-c|--configuration)
			configuration="$2"
			shift 2
			;;
		--coverage)
			coverage=1
			shift
			;;
		--project)
			only_project="$2"
			shift 2
			;;
		-h|--help)
			sed -n '2,6p' "$0"
			exit 0
			;;
		*)
			echo "Unknown argument: $1" >&2
			exit 1
			;;
	esac
done

ensure_dotnet() {
	export DOTNET_CLI_TELEMETRY_OPTOUT=1
	export PATH="${HOME}/.dotnetup:${PATH}"

	if ! command -v dotnetup >/dev/null
	then
		echo "Installing dotnetup."
		curl -fsSL https://aka.ms/dotnetup/get-dotnetup.sh | bash
		export PATH="${HOME}/.dotnetup:${PATH}"
	fi

	# Same channels as .github/actions/setup-dotnet. global.json alone would install only 11.
	dotnetup sdk install 10.0 11.0 --no-progress --interactive false
	if [[ "$(uname)" == Darwin ]]
	then
		install_dir="$HOME/Library/Application Support/dotnetup/dotnet"
	else
		install_dir="${XDG_DATA_HOME:-$HOME/.local/share}/dotnetup/dotnet"
	fi
	export DOTNET_ROOT="$install_dir"
	export PATH="$install_dir:$HOME/.dotnetup:$PATH"

	if ! command -v dotnet >/dev/null
	then
		echo "dotnet is not on PATH after dotnetup sdk install ($install_dir)." >&2
		exit 1
	fi

	# wasm-tools is a workload (not a local tool). The IDs are listed in .config/dotnet-tools.json.
	dotnet workload install wasm-tools wasm-tools-net10 --skip-manifest-update
}

# The Azurite tests install Azurite with npm, as the Breakdance.Azurite package does for its consumers.
ensure_node() {
	# WSL puts Windows' PATH after Linux's, so a missing Linux npm finds Windows' copy under /mnt, which cannot run Azurite here.
	local npm_path
	npm_path="$(command -v npm || true)"
	if [[ -z "$npm_path" || "$npm_path" == /mnt/* ]]
	then
		echo "The Azurite tests need Node.js and npm. From Windows: wsl -u root -- apt-get install -y nodejs npm" >&2
		exit 1
	fi

	# A distro's npm installs global packages under /usr/lib, which only root can write; the build installs Azurite globally.
	export NPM_CONFIG_PREFIX="$HOME/.npm-global"
	mkdir -p "$NPM_CONFIG_PREFIX"
	export PATH="$NPM_CONFIG_PREFIX/bin:$PATH"
}

root="$(cd "$(dirname "$0")/.." && pwd)"
src="$root/src"
cd "$src"

if [[ "$root" == /mnt/* ]]
then
	echo "This clone is on drvfs ($root). Use a Linux-filesystem path such as ~/src/Breakdance." >&2
	exit 1
fi

ensure_dotnet
ensure_node

coverage_dir="$root/artifacts/coverage"
if [[ "$coverage" -eq 1 ]]
then
	rm -rf "$coverage_dir"
	mkdir -p "$coverage_dir"
fi

dotnet build CloudNimble.Breakdance.slnx --configuration "$configuration"

failed=0
for project_dir in CloudNimble.Breakdance.Tests.*/
do
	project="${project_dir%/}"
	if [[ -n "$only_project" && "$project" != "$only_project" ]]
	then
		continue
	fi

	project_file="$(ls "$project"/*.csproj)"
	frameworks="$(dotnet msbuild "$project_file" -getProperty:TargetFrameworks)"
	if [[ -z "$frameworks" ]]
	then
		frameworks="$(dotnet msbuild "$project_file" -getProperty:TargetFramework)"
	fi

	for framework in ${frameworks//;/ }
	do
		# .NET Framework test applications need Windows; Linux and macOS have no runtime for them.
		if [[ "$framework" =~ ^net[0-9]{2,3}$ ]]
		then
			echo "Skipping $project $framework (.NET Framework runs on Windows only)"
			continue
		fi

		args=(test --project "$project_file" --configuration "$configuration" --no-build -f "$framework")
		if [[ "$coverage" -eq 1 ]]
		then
			output="$coverage_dir/${project}-${framework}.cobertura.xml"
			settings="$project/coverage.settings.xml"
			if [[ ! -f "$settings" ]]
			then
				settings="coverage.settings.xml"
			fi
			args+=(--coverage --coverage-output-format cobertura --coverage-output "$output" --coverage-settings "$(realpath "$settings")")
		fi

		echo "dotnet ${args[*]}"
		if ! dotnet "${args[@]}"
		then
			failed=1
		fi
	done
done

if [[ "$coverage" -eq 1 ]]
then
	cd "$root"
	dotnet tool restore
	for report in "$coverage_dir"/*.cobertura.xml
	do
		# No floors yet (scripts/check-coverage.ps1), so the numbers are reported, not gated.
		dotnet dotcov report "$report" --exclude-test-code --exclude-generated --no-color
	done
fi

exit "$failed"
