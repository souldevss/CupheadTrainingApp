// Developer utility: refresh the native data snapshot from the shared web source.
const fs = require('node:fs'), vm = require('node:vm'), path = require('node:path');
process.chdir(path.resolve(__dirname, '..'));
const context = { location: { origin: 'native' }, window: {} };
vm.createContext(context);
const run = source => vm.runInContext(source, context);
const read = file => fs.readFileSync(file, 'utf8');
run(read('Web/data.js')); run('const categories = speedrunCategories;');
run(read('Web/js/wr-times.js') + ';updateReferenceTimes();');
run(read('Web/js/boss-card-data.js'));
const language = read('Web/js/language.js');
run(language.slice(0, language.indexOf('function getActiveLanguage()')));
run(language.slice(language.indexOf('const cupheadNamesPtBr'), language.indexOf('function cupheadDisplayName')));
run('for(const category of categories)for(const route of category.subOptions || [category])if(route.residual)route.residual.times=generateRankTimes(route.residual.fRankTime,{wrTime:route.residual.wrTime,fallbackMultipliers:route.rankMultipliers || defaultRankMultipliers});');
const snapshot = run('JSON.stringify({categories,ranks,ranksStyles,cards:BOSS_CARD_ASSETS,translations:TRANSLATIONS,names:cupheadNamesPtBr})');
fs.writeFileSync('NativeUI/design.json', snapshot);
console.log('Updated NativeUI/design.json from shared categories, ranks, artwork and translations.');
