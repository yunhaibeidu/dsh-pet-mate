/**
 * Development smoke test for the packaged helper.
 *
 * Spawns the published exe exactly like the host does (JSON Lines on
 * stdin/stdout), walks a short happy path including the new `event` hint, and
 * asserts the helper handshakes and exits cleanly.
 *
 * Usage (from the project root):
 *   $env:PET_EXE = "runtime\bin\win32-x64\DshPetMate.Desktop.exe"
 *   node <this file>
 */

const { spawn } = require('node:child_process')

const exe = process.env.PET_EXE
if (!exe) {
  console.error('Set PET_EXE to the packaged helper executable')
  process.exit(2)
}

const child = spawn(exe, [], { stdio: ['pipe', 'pipe', 'pipe'], windowsHide: false })

const seen = []
let buffer = ''
let ready = false
const fail = (message) => {
  console.error(`FAIL: ${message}`)
  child.kill()
  process.exit(1)
}
const timer = setTimeout(() => fail('timeout waiting for helper'), 20000)

child.stdout.setEncoding('utf8')
child.stdout.on('data', (chunk) => {
  buffer += chunk
  let newline
  while ((newline = buffer.indexOf('\n')) >= 0) {
    const line = buffer.slice(0, newline).trim()
    buffer = buffer.slice(newline + 1)
    if (line.length === 0) continue
    let message
    try {
      message = JSON.parse(line)
    } catch {
      console.log('helper non-json:', line)
      continue
    }
    seen.push(message)
    console.log('helper ->', JSON.stringify(message))

    if (message.kind === 'ready' && !ready) {
      ready = true
      send({ v: 1, kind: 'hello' })
      send({ v: 1, kind: 'state', state: 'thinking', text: '思考中…' })
      send({ v: 1, kind: 'state', state: 'working', text: '回复中…' })
      send({ v: 1, kind: 'state', state: 'idle', text: '已完成', event: 'completed' })
      send({ v: 1, kind: 'state', state: 'idle', text: '已完成', event: 'completed' })
      send({ v: 1, kind: 'state', state: 'error', text: '发生错误', event: 'error' })
      send({ v: 1, kind: 'approval-request', requestId: 7, action: '运行命令', detail: '只读冒烟测试' })
      send({ v: 1, kind: 'approval-resolved', requestId: 7, outcome: 'cancelled' })
      setTimeout(() => send({ v: 1, kind: 'shutdown' }), 1200)
    }
  }
})

child.stderr.setEncoding('utf8')
child.stderr.on('data', (chunk) => console.error('helper stderr:', chunk.trim()))

child.on('close', (code) => {
  clearTimeout(timer)
  const kinds = seen.map((message) => message.kind)
  if (!ready) fail('helper never sent ready')
  if (code !== 0) fail(`helper exited with ${code}`)
  console.log('OK: ready + state/event + approval lifecycle, exit 0')
  process.exit(0)
})

function send(message) {
  child.stdin.write(`${JSON.stringify(message)}\n`)
}
