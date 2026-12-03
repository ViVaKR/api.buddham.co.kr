<#
.SYNOPSIS
    ARM64 시대정신 기반 Buddham API 배포 스크립트
#>

param(
    [ValidatePattern('^v\d+\.\d+\.\d+$')]
    [string]$Version = "v108.0.3"
)

$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $true

$ImageName  = "kimbumjun/buddham-api"
$Namespace  = "buddham"
$Deployment = "buddham-api-deploy"
$YamlPath   = "k8s/buddham-api.yaml"

$Stamp   = Get-Date -Format "yyyyMMdd-HHmmss"
$Sha     = (git rev-parse --short HEAD).Trim()
$Tag     = "$Version-$Stamp-$Sha"   # 예: v108.0.3-20261203-121300-a1b2c3d

# 빌드 전에 yaml 자리표시자부터 확인
$Yaml = Get-Content $YamlPath -Raw
if (-not $Yaml.Contains("${ImageName}:__TAG__")) {
    throw "$YamlPath 에 '${ImageName}:__TAG__' 가 없습니다."
}

Write-Host "▶ [1/3] 오직 ARM64 빌드: $Tag" -ForegroundColor Cyan
docker buildx build `
  --platform linux/arm64 `
  -t "${ImageName}:${Tag}" `
  -t "${ImageName}:latest" `
  -f Buddham.Api/Dockerfile `
  --push .
Write-Host "Docker Hub Push 완료!" -ForegroundColor Green

Write-Host "▶ [2/3] 새 태그로 배포..." -ForegroundColor Cyan
$Yaml.Replace("__TAG__", $Tag) | kubectl apply -f -

Write-Host "▶ [3/3] 롤아웃 상태 모니터링..." -ForegroundColor Cyan
kubectl rollout status "deployment/$Deployment" -n $Namespace --timeout=180s

Write-Host "🎉 배포 완벽 종료: $Tag" -ForegroundColor Green


# # 배포에 지정된 이미지 태그
# kubectl get deployment buddham-api-deploy -n buddham -o jsonpath='{.spec.template.spec.containers[0].image}'

# # 파드가 실제로 쓰는 이미지 digest
# kubectl get pod -n buddham -l app=buddham-api -o jsonpath='{.items[0].status.containerStatuses[0].imageID}'

# # 문제가 생기면 이전 버전으로 롤백
# kubectl rollout undo deployment/buddham-api-deploy -n buddham
