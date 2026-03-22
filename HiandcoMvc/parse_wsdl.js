const fs = require('fs');
const content = fs.readFileSync('wsdl.xml', 'utf16le'); // or utf8 depending on how curl downloaded it. Try utf8 first if 16le fails.
const regex = /<wsdl:operation name="([^"]+)"/g;
let match;
const ops = new Set();
while ((match = regex.exec(content)) !== null) {
    if (match[1].toLowerCase().includes('urun') || match[1].toLowerCase().includes('select')) {
        ops.add(match[1]);
    }
}
if (ops.size === 0) {
    // Try utf8
    const contentUtf8 = fs.readFileSync('wsdl.xml', 'utf8');
    while ((match = regex.exec(contentUtf8)) !== null) {
        if (match[1].toLowerCase().includes('urun') || match[1].toLowerCase().includes('select')) {
            ops.add(match[1]);
        }
    }
}
console.log(Array.from(ops).sort().join('\n'));
