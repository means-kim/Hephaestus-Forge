// SAV-29 · CDX-22. 저장 실패도 판정표에 남기고 실패 코드로 종료한다.
const fs=require('node:fs')
const path=require('node:path')
const assert=require('node:assert/strict')
const {isDeepStrictEqual:equal}=require('node:util')
const {PGlite}=require('@electric-sql/pglite')
const root=path.resolve(__dirname,'../..')
const read=f=>fs.readFileSync(path.join(root,f),'utf8').replaceAll('\r','')
const original=read('docs/features/data-save/spec-original.md')
const items=original.split('# 19. ')[1].split('\n# ')[0].split('\n').filter(s=>s.startsWith('- [ ] ')).map(s=>s.slice(6))
assert.equal(items.length,24)
const results=new Map()
const key=n=>typeof n==='number'?'SAV-TC-'+String(n).padStart(2,'0'):n
function record(n,step,want,actual,verdict){
    const id=key(n)
    assert(!results.has(id),id)
    results.set(id,[id,typeof n==='number'?items[n-1]:step,typeof n==='number'?step:'',want,actual,verdict])
    if(verdict==='실패') console.error(id,want,actual)
}
function check(n,step,want,value,target){
    const ok=equal(value,target)
    record(n,step,want,JSON.stringify(value)+(ok?'':' (기준 '+JSON.stringify(target)+')'),ok?'통과':'실패')
}
const unknown=(n,step,want,why)=>record(n,step,want,why,'미확인')
const evidence=new Map()
async function verify(db,file,mark){
    const sql=read('docs/features/'+file+'.sql')
    await db.exec('begin')
    try {
        if(file==='codex/verify') await db.exec(read('Tools/CaseCheck/player.sql'))
        else await db.exec("select setseed(0.31),set_config('request.jwt.claims','{}',true)")
        await assert.rejects(db.exec(sql),e=>{
            if(e.code!=='P0001' || e.message!==mark+'_OK rollback') throw e
            return true
        })
    } finally {await db.exec('rollback')}
    evidence.set(file,sql)
    console.log(mark+'_OK rollback')
}
function known(n,file,marker,want,actual){
    assert(evidence.get(file).includes(marker))
    record(n,file+' · '+marker,want,actual,'통과')
}
async function main(){
    const time=performance.now()
    const db=new PGlite()
    const dir='supabase/migrations/'
    const files=fs.readdirSync(path.join(root,dir)).filter(f=>f.endsWith('.sql')).sort()
    let balance
    try {
        await db.exec(read('Tools/CaseCheck/auth.sql'))
        for(const f of files) await db.exec(read(dir+f))
        await verify(db,'game-flow/verify','RUN')
        await verify(db,'game-flow/verify-play-state','PLAY')
        await verify(db,'game-flow/verify-finish','FINISH')
        await verify(db,'codex/verify','CODEX')
        await verify(db,'data-save/verify-recovery','SAVE_RECOVERY')
        await verify(db,'data-save/verify-reset','SAVE_RESET')
        const active=await db.query('select balance_version_id from balance_versions where is_active')
        assert.equal(active.rows.length,1)
        balance=active.rows[0].balance_version_id
        await require('./save-probes.cjs')({db,check,unknown,balance})
    } finally {await db.close()}
    unknown(1,'모의 인증 식별자와 다른 표시는 식별자 caseb로 초기화','ID와 비밀번호로 가입 성공','실제 Auth와 비밀번호 처리 필요')
    unknown(2,'프로필 CaseA와 casea 충돌 23505, 인증 메타데이터 변경 후 최초 표기 유지','중복 거절, 최초 ID 표기 유지','실제 Auth 가입 중복 처리 미확인')
    unknown(3,'모의 세션과 initialize_player의 세션 ID 일치','자동 로그인 후 타이틀 이동','실제 가입 및 클라이언트 전환 필요')
    unknown(4,'계정 ID만 있고 세션 ID가 없으면 AUTH_REQUIRED, 결과 없음','자동 로그인 없이 인증 요구','실제 재실행과 세션 복원 확인 필요')
    known(7,'game-flow/verify','FAIL RUN','새 회차 시작과 장비·재화·상점 초기화','진행 중, 최고 +0, 대장간 1단계, 초기 상태 검사 통과')
    known(14,'game-flow/verify','FAIL KEEP','재실행 후 유물과 대기 효과 유지','R12 무료 1회와 SB02 1회 유지')
    known(15,'game-flow/verify','FAIL RESTART','새 실행 ID에서 파괴 버프만 제거','파괴 버프 0건, restarted')
    known(16,'game-flow/verify','FAIL SAME_EXECUTION','같은 실행 ID 재개 시 파괴 버프 유지','파괴 버프 1건, 제거 이벤트 없음')
    unknown(17,'시간·도감 저장 도중 예외로 원복, 장애 제거 후 같은 ID와 본문으로 성공','1·2·4초 후 재시도, 실패 시 진행 중지와 수동 재시도·타이틀 제공','실제 통신과 재시도 간격·화면 미확인')
    unknown(23,'SAVE_RESET_OK와 새 모의 세션의 계정 UUID·인증 식별자·최초 표기·분석 ID 보존, 저장 없음','계정 유지, 진행 초기화와 세션·백업 무효화','실제 인증·경고·3초 홀드 미확인')
    for(let i=1;i<=24;i++) assert(results.has(key(i)),key(i))
    assert.equal(results.size,39)
    const body=['# SAV-29 · CDX-22 저장과 복구 대조','',
        '[저장 원문 §19](../../features/data-save/spec-original.md) · [확정본 §4~6](../../features/data-save/spec-fixed.md) · [도감 §7](../../features/codex/spec-fixed.md)','',
        '저장소 루트에서 [PGlite 설치 방법](../../../Tools/CaseCheck/README.md)에 따라 NODE_PATH를 지정하고 `node Tools/CaseCheck/data-save.cjs`를 실행한다.',
        'Node.js 24, PGlite 0.6.4 메모리 DB, 마이그레이션 '+files.length+'개, 게임 0.1.0, 밸런스 '+balance+', 스키마 1을 사용했다. 원문 순서로 SAV-TC 번호를 붙였다.',
        '두 가상 계정과 인증 모형을 썼다. 응답 유실은 서버가 확정한 요청을 같은 ID·버전·본문으로 다시 보냈다. 재실행은 실행 ID를 교체했다. 실제 인증·통신·화면은 미확인이다.',
        '저장 실패는 시험용 트리거로 예외를 일으켰다. 정상 저장, 회차, 진행, 통계, 백업, 도감, 확정 요청의 행 전체를 오류 전후에 비교했다.',
        'Q17 시험은 동기화 직후 현재 장비 종류만 존재하지 않는 EQ-999로 바꾸고 새 실행 ID로 load_game의 resume을 호출했다. 세 조건은 매번 같은 원본에서 시작한다. 응답 성공 여부, 응답 장비, 현재 장비, 백업 장비 순으로 표시한다. 빈 백업은 null로 표시한다.',
        '표의 배열은 기대값에 적힌 순서를 따른다. 통과 범위는 로컬 서버 동작에 한정한다. 실패가 있으면 판정표와 실행 결과가 같아도 종료 코드 1을 반환한다.',
        '서버에서는 종료 상태와 복귀 단계까지 확인했다. 실제 20초 본편 및 크레딧 재생, 입력 간격 200ms, 응답 대기 최초 1초 산입과 B02 정지 시간은 클라이언트 확인이 필요하다.','',
        ...[...evidence.keys()].map(f=>'- ['+f+'](../../features/'+f+'.sql) 롤백 표식 확인'),'']
    for(const [prefix,title] of [['SAV','저장 원문 24건'],['BK','직전 백업과 손상 복구'],['CDX','도감 거래와 복원']]){
        body.push('## '+title,'',prefix==='SAV'?'| 사례 | 원문 | 재현 단계·근거 | 기대값 | 실제값·미결 사유 | 판정 |':'| 사례 | 재현 단계 | 기대값 | 실제값 | 판정 |',
            prefix==='SAV'?'|---|---|---|---|---|---|':'|---|---|---|---|---|')
        for(const id of [...results.keys()].sort().filter(id=>id.startsWith(prefix))){
            const row=results.get(id).slice()
            if(prefix!=='SAV') row.splice(2,1)
            body.push('| '+row.join(' | ')+' |')
        }
        body.push('')
    }
    const file='docs/qa/cases/data-save.md'
    const report=body.join('\n')
    if(process.argv.includes('--write')) fs.writeFileSync(path.join(root,file),report)
    else assert.equal(read(file)===report,true,'기록과 재현 결과가 다릅니다')
    const counts=Object.groupBy([...results.values()],row=>row.at(-1))
    const ms=Math.round(performance.now()-time)
    console.log(files.length,'migrations',Object.fromEntries(Object.entries(counts).map(([k,v])=>[k,v.length])),ms,'ms')
    assert(ms<60000)
    if(counts['실패']) process.exitCode=1
}
main().catch(e=>{console.error(e.stack?.slice(0,700),e.where);process.exitCode=1})
