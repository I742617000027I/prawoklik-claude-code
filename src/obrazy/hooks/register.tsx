import { atom, read, update } from 'claude-code'
import type { EngineInterface, Register } from 'claude-code'

// Numery obrazów z pola pisania, np. "1,2,3". Zmiana odświeża rząd nad polem.
const szkic = atom({ plugin: 'obrazy-w-rzedzie', key: 'szkic' } as const, '')

type Obraz = { nr: number; plik: string; proporcja: number }

const numery = (text: string) => [...new Set([...text.matchAll(/\[Image #(\d+)\]/g)].map(m => Number(m[1])))]

let folder: string | undefined
const znane = new Map<string, Obraz>()

// Claude Code zapisuje wklejone obrazy w <temp>\claude\<projekt>\<sesja>\images\<numer>.png
const znajdzFolder = async ($: EngineInterface) => {
  if (folder) return folder
  const temp = (await $.env.get('CLAUDE_CODE_TMPDIR')) ?? (await $.env.get('TEMP'))
  const sesja = await $.session.id()
  for (const f of await $.fs.list(`${temp}\\claude`)) {
    const kandydat = `${temp}\\claude\\${f.name}\\${sesja}\\images`
    if (f.kind === 'dir' && (await $.fs.exists(kandydat))) return (folder = kandydat)
  }
  return undefined
}

const wczytaj = async ($: EngineInterface, nr: number): Promise<Obraz | undefined> => {
  try {
    const katalog = await znajdzFolder($)
    if (!katalog) return undefined
    const plik = `${katalog}\\${nr}.png`
    const znany = znane.get(plik)
    if (znany) return znany
    const { base64 } = await $.fs.read(plik, { as: 'bytes', offset: 16, length: 8 })
    const b = new DataView(Uint8Array.fromBase64(base64).buffer)
    const obraz = { nr, plik, proporcja: b.getUint32(0) / b.getUint32(4) }
    znane.set(plik, obraz)
    return obraz
  } catch {
    return undefined // plik jeszcze się zapisuje albo nie jest PNG
  }
}

// Komórka terminala jest mniej więcej dwa razy wyższa niż szersza.
const KOMORKA = 2.1

// Największy rozmiar w komórkach, który mieści się w ramce i nie rozciąga obrazu widocznie (do 10%).
const dopasuj = (proporcja: number, kolumny: number, wiersze: number) => {
  let wynik = { c: kolumny, r: 1 }
  let pole = 0
  let najmniejszyBlad = Infinity
  for (let r = 1; r <= wiersze; r++) {
    for (let c = 1; c <= kolumny; c++) {
      const blad = Math.abs(Math.log(c / (r * KOMORKA) / proporcja))
      if (blad <= 0.1 ? c * r > pole : pole === 0 && blad < najmniejszyBlad) {
        wynik = { c, r }
        najmniejszyBlad = blad
        if (blad <= 0.1) pole = c * r
      }
    }
  }
  return wynik
}

// Każdy obraz dostaje taką samą ramkę 4:3. Ramki maleją, gdy obrazów jest dużo, żeby wszystkie się zmieściły.
const rzedy = ($: EngineInterface, e: Parameters<EngineInterface['ui']['resolve']>[0], obrazy: Obraz[], szerokosc: number, wysokosc: number) => {
  const { Box, Image, Text } = $.ui.resolve(e) as any
  let r = 7
  let kolumny = 0
  let wRzedzie = 1
  do {
    r--
    kolumny = Math.round((r * KOMORKA * 4) / 3)
    wRzedzie = Math.max(1, Math.floor((szerokosc + 1) / (kolumny + 3)))
  } while (r > 4 && Math.ceil(obrazy.length / wRzedzie) * (r + 2) > wysokosc)
  const wiersze: Obraz[][] = []
  for (let i = 0; i < obrazy.length; i += wRzedzie) wiersze.push(obrazy.slice(i, i + wRzedzie))
  return wiersze.map(w => (
    <Box flexDirection="row" columnGap={1}>
      {w.map(o => {
        const rozmiar = dopasuj(o.proporcja, kolumny, r)
        return (
          <Box width={kolumny + 2} height={r + 2}>
            <Box borderStyle="round" borderDimColor width={kolumny + 2} height={r + 2} alignItems="center" justifyContent="center">
              <Image source={{ file: o.plik, format: 'png' }} columns={rozmiar.c} rows={rozmiar.r} alt=" " />
            </Box>
            <Box position="absolute" bottom={0} left={1}>
              <Text> #{o.nr} </Text>
            </Box>
          </Box>
        )
      })}
    </Box>
  ))
}

const zapamietaj = async ($: EngineInterface, text: string) => {
  const teraz = numery(text).join(',')
  await update($, szkic, () => teraz)
}

export const register: Register = on => {
  on('prompt.edit', async ($, e, next) => {
    const pole = await next(e)
    await zapamietaj($, pole.text)
    return pole
  })

  on('prompt.change', async ($, e, next) => {
    await zapamietaj($, e.text)
    return next(e)
  })

  // Samo wysłanie nie zgłasza opróżnienia pola.
  on('prompt.submit', async ($, e, next) => {
    const wynik = await next(e)
    await zapamietaj($, (await $.prompt.read()).text)
    return wynik
  })

  on('ui.render', { component: 'AbovePrompt' }, async ($, e, next) => {
    const lista = await read($, szkic)
    if (e.surface !== 'terminal' || e.props.hasSurvey || !lista) return next(e)
    const nr = lista.split(',').map(Number)
    const obrazy = (await Promise.all(nr.map(n => wczytaj($, n)))).filter(o => o !== undefined)
    // Świeżo wklejony obraz bywa zapisany chwilę po pojawieniu się napisu.
    if (obrazy.length < nr.length) $.clock.after(50, () => $.ui.invalidate('ui.render'))
    if (!obrazy.length) return next(e)
    const { Box } = $.ui.resolve(e)
    return <Box flexDirection="column">{rzedy($, e, obrazy, e.props.bodyColumns, e.props.maxRows)}</Box>
  })

  on('ui.render', { component: 'UserMessage' }, async ($, e, next) => {
    const nr = numery(e.props.text)
    if (e.surface !== 'terminal' || !nr.length) return next(e)
    const obrazy = (await Promise.all(nr.map(n => wczytaj($, n)))).filter(o => o !== undefined)
    if (!obrazy.length) return next(e)
    const { Box } = $.ui.resolve(e)
    return (
      <Box flexDirection="column">
        {await next(e)}
        <Box flexDirection="column" paddingLeft={2}>{rzedy($, e, obrazy, (e.viewport?.columns ?? 100) - 6, 22)}</Box>
      </Box>
    )
  })
}
