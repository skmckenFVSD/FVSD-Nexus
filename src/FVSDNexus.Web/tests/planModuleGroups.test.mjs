import { readFile } from 'node:fs/promises'
import assert from 'node:assert/strict'
import test from 'node:test'
import ts from 'typescript'
const source=await readFile(new URL('../src/planModuleGroups.ts',import.meta.url),'utf8')
const compiled=ts.transpileModule(source,{compilerOptions:{target:ts.ScriptTarget.ES2023,module:ts.ModuleKind.ESNext}}).outputText
const { groupPlanModules }=await import(`data:text/javascript;base64,${Buffer.from(compiled).toString('base64')}`)
const module=(id,group,order,sort)=>({id,name:id,moduleGrouping:group,moduleGroupingOrder:order,sortOrder:sort})
test('configured choice order groups modules and existing sort order orders children',()=>{
 const rows=[module('Writing','Literacy',2,13),module('Intervention',null,null,5),module('Math','Numeracy',3,14),module('Details','General',1,1),module('Reading','Literacy',2,7)]
 const groups=groupPlanModules(rows)
 assert.deepEqual(groups.map(group=>group.name),['General','Literacy','Numeracy','Ungrouped'])
 assert.deepEqual(groups[1].modules.map(item=>item.id),['Reading','Writing'])
 assert.deepEqual(rows.map(item=>item.id),['Writing','Intervention','Math','Details','Reading'])
})
test('only supplied navigation modules appear, with unassigned definitions retained',()=>{
 const groups=groupPlanModules([module('Goals','General',1,6),module('Other','',null,5)])
 assert.equal(groups.length,2)
 assert.equal(groups[1].name,'Ungrouped')
 assert.deepEqual(groupPlanModules([]),[])
})
