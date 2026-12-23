// 실제 서비스와 분리한 소스만 준비한다. 빌드와 Editor 실행은 별도다.
const fs = require('node:fs')
const path = require('node:path')
const {tmpdir} = require('node:os')
const {execFileSync} = require('node:child_process')
const git = (...args) => execFileSync('git', args, {encoding:'utf8'}).trim()
const sha = git('rev-parse', 'HEAD')
const project = ['Assets','Packages','ProjectSettings']
if (git('diff','--name-only','origin/integration/next',sha,'--',...project))
    throw Error('Use the integrated project tree')
const files = git('ls-tree','-r','--name-only',sha,'--',...project).split('\n')
if (files.some(file => /Offline\.cs|LocalPlay|memory\.cjs|cases\.cjs|\.sql$/i.test(file)))
    throw Error('Editor fixture in project')
const root = fs.mkdtempSync(path.join(tmpdir(), 'hf-web-'+sha.slice(0,8)+'-'))
const archive = path.join(root,'source.tar')
execFileSync('git',['archive','-o',archive,sha,...project])
execFileSync('tar',['-xf',archive,'-C',root])
fs.unlinkSync(archive)
const repo = path.join(root,'Assets/01_Script/Core/5.Repository')
const api = path.join(repo,'SupabaseApi.cs')
fs.writeFileSync(api, [
    '#if !UNITY_WEBGL && !UNITY_EDITOR',
    '#error WebGL player fixture only.',
    '#endif',
    'public static class SupabaseApi',
    '{',
    '    public const string Url = "http://127.0.0.1:18742";',
    '    public const string PublishableKey = "local-only";',
    '}', ''
].join('\n'))
for (const file of files.filter(file => /^Assets\/01_Script\/.*\.cs$/.test(file))) {
    const code = fs.readFileSync(path.join(root,file),'utf8')
    if (/supabase\.co|https:\/\/|LOCAL PLAY|PGlite|Process\.Start/i.test(code))
        throw Error('Review endpoint or Editor fixture in '+file)
}
fs.writeFileSync(path.join(root,'local-web.json'), JSON.stringify({sha}))
console.log('LOCAL_WEB_SOURCE',sha,root)
