#!/usr/bin/env node
/**
 * Development-only mock host for the WPF helper.
 *
 * Usage:
 *   $env:DSH_PETMATE_DOTNET = "G:\...\tmp\dotnet\dotnet.exe"
 *   node scripts/mock-host.cjs
 *
 * It sends a state update and an approval request, then resolves and shuts the
 * helper down. The real host replaces this with the DSH plugin bridge.
 */

const { spawn } = require('node:child_process')
const path = require('node:path')

const helper = process.env.DSH_PETMATE_HELPER
const dotnet = process.env.DSH_PETMATE_DOTNET
if (!helper && !dotnet) {
  console.error('Set DSH_PETMATE_HELPER (self-contained exe) or DSH_PETMATE_DOTNET (dev)')
  process.exit(2)
}

const dll = path.resolve(__dirname, '..', 'desktop', 'bin', 'Release', 'net10.0-windows', 'DshPetMate.Desktop.dll')
const command = helper ?? dotnet
const args = helper ? [] : [dll]
const child = spawn(command, args, { stdio: ['pipe', 'pipe', 'pipe'], windowsHide: false })

let buffer = ''
let ready = false
const timer = setTimeout(() => {
  console.error('timeout waiting for helper')
  child.kill()
  process.exit(1)
}, 15000)

child.stdout.setEncoding('utf8')
child.stdout.on('data', (chunk) => {
  buffer += chunk
  let newline
  while ((newline = buffer.indexOf('\n')) >= 0) {
    const line = buffer.slice(0, newline).trim()
    buffer = buffer.slice(newline + 1)
    if (line.length === 0) continue
    let message
    try { message = JSON.parse(line) } catch { console.log('non-json:', line); continue }
    console.log('helper ->', message)
    if (message.kind === 'ready' && !ready) {
      ready = true
      send({ v: 1, kind: 'state', state: 'working', text: '正在测试' })
      send({ v: 1, kind: 'approval-request', requestId: 1, action: '运行命令', detail: '只读测试：输出一行文字，不读写文件' })
      setTimeout(() => {
        send({ v: 1, kind: 'approval-resolved', requestId: 1, outcome: 'cancelled' })
        send({ v: 1, kind: 'shutdown' })
      }, 800)
    }
  }
})

child.stderr.setEncoding('utf8')
child.stderr.on('data', (chunk) => console.error('helper stderr:', chunk))

child.on('close', (code) => {
  clearTimeout(timer)
  console.log('helper exited', code)
  process.exit(ready ? 0 : 1)
})

function send(message) {
  child.stdin.write(JSON.stringify(message) + '\n')
}
