#!/usr/bin/env bash
# Clean-install check: installs the latest published x402-mcp-dotnet the way a stranger would, builds a tiny app against it and runs it.
# Needs curl and the .NET SDK on PATH. Nothing from a repo checkout is used. GH_TOKEN, when set, only lifts the API rate limit.
set -euo pipefail

repo="Egoushka/x402-mcp-dotnet"
packages=("Egoushka.X402.Mcp")
main_package="Egoushka.X402.Mcp"

fail() { echo "OUTSIDER-FAIL: $*" >&2; exit 1; }
need() { command -v "$1" >/dev/null 2>&1 || fail "'$1' is not on PATH; a stranger needs it to use x402-mcp-dotnet"; }

need curl
need dotnet
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1

work="$(mktemp -d)"
server_pid=""
cleanup() {
  if [ -n "$server_pid" ]; then kill "$server_pid" 2>/dev/null || true; fi
  rm -rf "$work"
}
trap cleanup EXIT

auth=()
if [ -n "${GH_TOKEN:-}" ]; then auth=(-H "Authorization: Bearer ${GH_TOKEN}"); fi

# The newest release of any kind: /releases/latest skips prereleases, which a stranger can still install.
release_json="$work/release.json"
status="$(curl -sSL ${auth[@]+"${auth[@]}"} -H "Accept: application/vnd.github+json" -o "$release_json" -w '%{http_code}' \
  "https://api.github.com/repos/${repo}/releases?per_page=1")" || fail "cannot reach the GitHub releases API"
[ "$status" = "200" ] || fail "the GitHub releases API answered ${status} for ${repo}"
# Skip only on a positive answer of zero releases: HTTP 200 with an empty list. Every other answer fails.
if [ "$(tr -d '[:space:]' <"$release_json")" = "[]" ]; then
  echo "OUTSIDER-SKIP: ${repo} has no published release yet; nothing to install"
  exit 0
fi
tag="$(grep -m1 '"tag_name"' "$release_json" | sed -E 's/.*"tag_name"[[:space:]]*:[[:space:]]*"([^"]+)".*/\1/' || true)"
[ -n "$tag" ] || fail "the GitHub releases API answered 200 for ${repo}, but no release tag could be read"
version="${tag#v}"
echo "latest release: ${tag}"

framework="net$(dotnet --version | cut -d. -f1).0"
app="$work/app"
mkdir -p "$app"

# 1. packages from nuget.org at the release's version; 2. else the .nupkg files attached to the release
write_nuget_config() {
  {
    echo '<configuration><packageSources><clear />'
    if [ -d "$work/feed" ]; then echo "<add key=\"release\" value=\"$work/feed\" />"; fi
    echo '<add key="nuget.org" value="https://api.nuget.org/v3/index.json" />'
    echo '</packageSources></configuration>'
  } >"$app/nuget.config"
}

fetch_release_assets() {
  mkdir -p "$work/feed"
  local url count=0
  while IFS= read -r url; do
    curl -fsSL -o "$work/feed/$(basename "$url")" "$url" || fail "cannot download ${url}"
    count=$((count + 1))
  done < <(grep -o '"browser_download_url"[[:space:]]*:[[:space:]]*"[^"]*\.nupkg"' "$release_json" | sed -E 's/.*"(https:[^"]*)"/\1/')
  [ "$count" -gt 0 ] || fail "${main_package} ${version} is not on nuget.org and release ${tag} has no .nupkg asset"
}

add_packages() {
  local id
  for id in "${packages[@]}"; do
    (cd "$app" && dotnet add package "$id" --version "$version") >"$work/add.log" 2>&1 || return 1
  done
}

cat >"$app/app.csproj" <<CS
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>${framework}</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
</Project>
CS
cat >"$app/Program.cs" <<'CS'
using System.ComponentModel;
using System.IO.Pipelines;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using x402;
using X402.Mcp;

// An MCP server with one paid tool and a client, connected in process. Nothing leaves the machine:
// calling the paid tool without a payment gets the price back (an x402 PaymentRequired).
var clientToServer = new Pipe();
var serverToClient = new Pipe();

var services = new ServiceCollection();
services.AddLogging();
services.WithHttpFacilitator("https://x402.org/facilitator/");
services.AddMcpServer()
    .WithStreamServerTransport(clientToServer.Reader.AsStream(), serverToClient.Writer.AsStream())
    .WithTools<HelloTools>()
    .WithX402Payments(o => o.PayTo = "0x209693Bc6afc0C5328bA36FaF03C514EF312287C");

await using var provider = services.BuildServiceProvider();
using var cts = new CancellationTokenSource();
var server = provider.GetRequiredService<McpServer>().RunAsync(cts.Token);

await using var client = await McpClient.CreateAsync(
    new StreamClientTransport(clientToServer.Writer.AsStream(), serverToClient.Reader.AsStream()));
var result = await client.CallToolAsync("hello", new Dictionary<string, object?> { ["name"] = "world" });

Console.WriteLine($"paid tool answered without payment: IsError={result.IsError}");
Console.WriteLine(result.StructuredContent?.ToString() ?? "(no price returned)");
if (result.IsError != true || result.StructuredContent is null)
{
    return 1;
}

await cts.CancelAsync();
clientToServer.Writer.Complete();
serverToClient.Writer.Complete();
try { await server; } catch (OperationCanceledException) { }
return 0;

[McpServerToolType]
public sealed class HelloTools
{
    [McpServerTool(Name = "hello"), Description("Greets by name.")]
    [PaidTool("1000")] // 0.001 USDC per call
    public static string Hello(string name) => $"Hello, {name}";
}
CS

write_nuget_config
if add_packages; then
  echo "installed ${main_package} ${version} from nuget.org"
else
  echo "${main_package} ${version} not on nuget.org; using the release assets"
  fetch_release_assets
  write_nuget_config
  add_packages || { cat "$work/add.log" >&2; fail "cannot install ${main_package} ${version}"; }
fi

(cd "$app" && dotnet build -c Release) >"$work/build.log" 2>&1 || { cat "$work/build.log" >&2; fail "the example app does not build against ${version}"; }
(cd "$app" && dotnet list package) | grep -F "${main_package}" || fail "${main_package} is not in the restored project"

# first run: a paid tool called without payment answers with its price
dotnet "$app/bin/Release/${framework}/app.dll" >"$work/run.log" 2>&1 || { cat "$work/run.log" >&2; fail "the example app failed"; }
cat "$work/run.log"
grep -q '"x402Version"' "$work/run.log" || fail "the paid tool did not answer with an x402 price"

echo "OUTSIDER-OK: ${main_package} ${version}"
