// 기본 실행은 읽기 전용이다. 실제 빌드는 통합 작업표와 격리 소스를 다시 확인한다.
const fs = require('node:fs')
const path = require('node:path')
const {tmpdir} = require('node:os')
const {execFileSync} = require('node:child_process')
const ids = require('../TaskCheck/ids.json')
const repo = path.resolve(__dirname, '../..')
const git = (...args) => execFileSync('git', args, {cwd: repo, encoding: 'utf8'}).trim()
const read = file => fs.readFileSync(file, 'utf8')
const base = 'origin/integration/next'

function blockers(text, expected) {
    const pending = []
    const seen = new Set()
    for (const item of text.split(/(?=^- \[)/m)) {
        const match = item.match(/^- \[([ xX])\] (\S+) /)
        if (!match) continue
        const id = match[2]
        if (!expected.includes(id) || seen.has(id)) throw Error('Check task ID ' + id)
        seen.add(id)
        if (match[1] === ' ' && !/^  - \*\*빌드 전용\*\* \S/m.test(item)) pending.push(id)
    }
    if (seen.size !== expected.length || !seen.size) throw Error('Incomplete task list')
    return pending
}

function checkSource(folder) {
    const root = fs.realpathSync(folder)
    const {sha} = JSON.parse(read(path.join(root, 'local-web.json')))
    if (!/^[a-f0-9]{40}$/.test(sha) || path.dirname(root) !== fs.realpathSync(tmpdir()) ||
        !path.basename(root).startsWith('hf-web-' + sha.slice(0, 8) + '-'))
        throw Error('Expected web-prepare output')
    const project = ['Assets', 'Packages', 'ProjectSettings']
    if (fs.readdirSync(root).some(name => ![...project, 'local-web.json'].includes(name)))
        throw Error('Use a fresh project')
    const api = 'Assets/01_Script/Core/5.Repository/SupabaseApi.cs'
    const tree = '--work-tree=' + root
    if (git('diff', '--name-only', base, sha, '--', ...project) ||
        git('diff', '--name-only', base, '--', ...project) ||
        git(tree, 'ls-files', '--others', '--', ...project) ||
        git('-c', 'core.safecrlf=false', tree, 'diff', '--name-only', sha, '--', ...project) !== api ||
        read(path.join(root, api)) !== require('./web-api.cjs'))
        throw Error('Stale or modified WebGL source')
    console.log('LOCAL_WEB_CHECK', sha, root)
    return root
}

function build(root) {
    const editor = 'C:/Program Files/Unity/Hub/Editor/6000.3.22f1/Editor/Unity.exe'
    const module = path.join(path.dirname(editor), 'Data/PlaybackEngines/WebGLSupport/modules.asset')
    if (!fs.existsSync(editor) || !fs.existsSync(module)) throw Error('WebGL module missing')
    const script = path.join(root, 'Assets/Editor/LocalWebPlayer.cs')
    const command = `
        $ErrorActionPreference = 'Stop'
        $root = $env:HF_WEB_PROJECT
        $editors = @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" |
            Where-Object { $_.CommandLine -match '-projectPath' -and $_.CommandLine -notmatch 'AssetImportWorker' })
        if ($editors.Count -ge 2 -or ($editors.CommandLine -match [regex]::Escape($root))) { throw 'Editor slot busy' }
        if ((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB -lt 6) { throw 'Memory below 6 GiB' }
        if (Test-Path -LiteralPath "$root/Temp/UnityLockfile") { throw 'Project locked' }
        $argsUnity = '-batchmode -quit -projectPath "{0}" -buildTarget WebGL -executeMethod LocalWebPlayer.Build -logFile "{0}/local-build.log"' -f $root
        $p = Start-Process -FilePath $env:HF_WEB_EDITOR -ArgumentList $argsUnity -WindowStyle Hidden -PassThru
        $live = Get-CimInstance Win32_Process -Filter "ProcessId=$($p.Id)"
        if (!$live.CommandLine.Contains($root)) { throw 'Project mismatch' }
        Write-Output "Unity PID $($p.Id) $root"
        $p.WaitForExit()
        exit $p.ExitCode
    `
    fs.mkdirSync(path.dirname(script), {recursive:true})
    fs.copyFileSync(path.join(__dirname, 'LocalWebPlayer.cs.txt'), script, fs.constants.COPYFILE_EXCL)
    execFileSync('powershell.exe', ['-NoProfile', '-NonInteractive', '-Command', command], {
        stdio:'inherit', windowsHide:true, env:{...process.env, HF_WEB_PROJECT:root, HF_WEB_EDITOR:editor}
    })
    if (!fs.existsSync(path.join(root, 'LocalWeb/index.html'))) throw Error('Missing WebGL output')
    console.log('LOCAL_WEB_BUILT', root)
}

function main([folder, option, feature, ...extra]) {
    if (!folder || (option && option !== '--build') || extra.length)
        throw Error('web-build.cjs <project> [--build <feature>]')
    const root = checkSource(folder)
    const eligible = []
    if (git('diff', '--name-only', base, '--', 'Tools/TaskCheck/ids.json', 'docs/features/*/tasks.md'))
        throw Error('Use integrated task lists')
    for (const [name, expected] of Object.entries(ids)) {
        const pending = blockers(git('show', base + ':docs/features/' + name + '/tasks.md'), expected)
        console.log(name, pending.length, pending[0] || 'ready')
        if (!pending.length) eligible.push(name)
    }
    if (!option) return
    if (!eligible.includes(feature)) throw Error('Build blocked for ' + feature)
    build(root)
}

if (require.main === module) main(process.argv.slice(2))
module.exports = {blockers}
