// 로컬 WebGL 출력과 메모리 API만 같은 출처에서 제공한다.
const fs = require('node:fs')
const http = require('node:http')
const path = require('node:path')
const {tmpdir} = require('node:os')
const {pipeline} = require('node:stream')
const origin = 'http://127.0.0.1:18742'
const mime = {
    '.html':'text/html; charset=utf-8', '.js':'application/javascript',
    '.css':'text/css', '.wasm':'application/wasm', '.png':'image/png',
    '.ico':'image/x-icon', '.svg':'image/svg+xml', '.data':'application/octet-stream',
    '.json':'application/json', '.jpg':'image/jpeg'
}

function server(root, api) {
    return http.createServer(async (req,res) => {
        const stop = status => { res.writeHead(status); res.end() }
        res.setHeader('Cache-Control','no-store')
        res.setHeader('Content-Security-Policy',"default-src 'self'; connect-src 'self'; script-src 'self' 'unsafe-inline' 'wasm-unsafe-eval' blob:; worker-src 'self' blob:; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; frame-ancestors 'none'; base-uri 'none'; form-action 'none'")
        if (req.headers.host !== '127.0.0.1:18742' ||
            (req.headers.origin && req.headers.origin !== origin)) return stop(403)
        try {
            if (req.method === 'GET' && req.url === '/auth/v1/user') return await api(req,res)
            if (req.method === 'POST' && req.headers.origin === origin &&
                /^\/(auth\/v1\/|rest\/v1\/rpc\/)/.test(req.url)) return await api(req,res)
            if (!['GET','HEAD'].includes(req.method)) return stop(405)
            let file = req.url.split('?')[0]
            if (file === '/') file = '/index.html'
            if (!/^\/(index\.html|(?:Build|TemplateData|StreamingAssets)\/[\w./-]+)$/.test(file) ||
                file.includes('..')) return stop(404)
            const type = mime[path.extname(file.replace(/\.br$/,''))]
            const target = path.join(root,file)
            if (!type || !fs.existsSync(target) || !fs.realpathSync(target).startsWith(root+path.sep) ||
                !fs.statSync(target).isFile()) return stop(404)
            res.setHeader('Content-Type',type)
            if (file.endsWith('.br')) res.setHeader('Content-Encoding','br')
            if (req.method === 'HEAD') return res.end()
            pipeline(fs.createReadStream(target),res,() => {})
        } catch {
            if (!res.headersSent) stop(500)
            else res.destroy()
        }
    })
}

async function start() {
    const project = fs.realpathSync(process.argv[2])
    const {sha} = JSON.parse(fs.readFileSync(path.join(project,'local-web.json'),'utf8'))
    const output = path.join(project,'LocalWeb')
    if (path.dirname(project) !== fs.realpathSync(tmpdir()) ||
        !path.basename(project).startsWith('hf-web-'+sha.slice(0,8)+'-') ||
        fs.realpathSync(output) !== output || !fs.existsSync(path.join(output,'index.html')))
        throw Error('Expected local WebGL output')
    const api = await require('../CaseCheck/web-mock.cjs').createMock()
    const app = server(output,api)
    app.once('close',() => api.close())
    process.once('SIGINT',() => app.close())
    app.listen(18742,'127.0.0.1',() => console.log('LOCAL_WEB',sha,origin))
}
if (require.main === module) start()
module.exports = {server}
