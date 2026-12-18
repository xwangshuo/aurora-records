/** 浏览器端文件下载与 Content-Disposition 解析 */

/** 触发浏览器下载一个 Blob */
export function downloadBlob(blob: Blob, filename: string): void {
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = filename
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
  URL.revokeObjectURL(url)
}

/**
 * 从 Content-Disposition 中解析文件名。
 * 兼容 `filename*=UTF-8''%E6%88%90%E7%BB%A9.xlsx` 与 `filename="report.xlsx"` 两种写法。
 */
export function filenameFromDisposition(disposition?: string): string | null {
  if (!disposition) return null

  const utf8 = /filename\*=UTF-8''([^;]+)/i.exec(disposition)
  if (utf8?.[1]) {
    try {
      return decodeURIComponent(utf8[1].trim())
    } catch {
      return utf8[1].trim()
    }
  }

  const plain = /filename="?([^";]+)"?/i.exec(disposition)
  return plain?.[1]?.trim() ?? null
}

/** 生成本地文件名：`前缀-日期.扩展名` */
export function datedFilename(prefix: string, ext: string, date = new Date()): string {
  const y = date.getFullYear()
  const m = String(date.getMonth() + 1).padStart(2, '0')
  const d = String(date.getDate()).padStart(2, '0')
  return `${prefix}-${y}${m}${d}.${ext}`
}