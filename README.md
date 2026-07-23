# TcpForwarder

A production-ready TCP forwarder for .NET 8. Transparently forwards local TCP connections to a remote target, with optional TLS support.

## Purpose

Designed for scenarios where a Windows jump host mediates between a client and a TLS-protected endpoint (e.g., AWS OpenSearch) that the client cannot reach directly.

```
Client  ⇄  TCP  ⇄  TcpForwarder (Windows)  ⇄  TLS  ⇄  AWS OpenSearch
```

## Build

```powershell
dotnet build -c Release
```

## Publish

Single-file self-contained executable (no .NET runtime required on target):

```powershell
.\publish.ps1
```

Output: `publish/TcpForwarder.exe`

Or manually:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o .\publish
```

## Usage

```powershell
# Basic TCP forward
TcpForwarder.exe --listen-port 9200 --target-host 10.0.0.50 --target-port 9200

# TLS forward to OpenSearch
TcpForwarder.exe ^
  --listen-host 0.0.0.0 ^
  --listen-port 9200 ^
  --target-host vpc-awsprod-es.us-east-1.es.amazonaws.com ^
  --target-port 443 ^
  --tls ^
  --verbose

# Debug mode (skip cert validation)
TcpForwarder.exe --target-host internal.service.local --target-port 8443 --tls --insecure
```

## Testing

From the client machine (Mac):

```bash
# Verify the forwarder is listening
curl -vk https://10.20.90.89:9200

# If forwarding to OpenSearch, test with an actual query
curl -k -X GET "https://10.20.90.89:9200/_cluster/health?pretty"

# HTTP target (no TLS on listener side)
curl http://10.20.90.89:9200/
```

## Command-Line Arguments

| Argument         | Default     | Description                                  |
|------------------|-------------|----------------------------------------------|
| `--listen-host`  | `0.0.0.0`   | IP address to bind                           |
| `--listen-port`  | `9200`      | Local port to listen on                      |
| `--target-host`  | *(required)*| Remote target hostname or IP                 |
| `--target-port`  | `443`       | Remote target port                           |
| `--tls`          | off         | Enable TLS when connecting to target         |
| `--insecure`     | off         | Skip certificate validation (debug only)     |
| `--verbose`      | off         | Enable verbose logging                       |

## Logging

Default output:

```
[14:23:01] Listening on 0.0.0.0:9200
[14:23:01] Forwarding to tls://vpc-awsprod-es.us-east-1.es.amazonaws.com:443
[14:23:15] [1] Client connected from 10.0.0.100:54321
[14:23:15] [1] Connected to target
[14:23:45] [1] Session ended
```

## Windows Firewall

Ensure the listening port is open:

```powershell
# Allow inbound TCP on the listening port
New-NetFirewallRule -DisplayName "TcpForwarder" `
  -Direction Inbound `
  -Protocol TCP `
  -LocalPort 9200 `
  -Action Allow
```

## Troubleshooting

| Symptom | Likely Cause |
|---------|-------------|
| Connection refused | Port not open in Windows Firewall |
| TLS handshake failed | Certificate mismatch; try `--insecure` to debug |
| Target connection failed | Target hostname not resolvable or unreachable |
| Connection resets | Target closed connection; check verbose logs |
