import pandas as pd
import numpy as np

buildings = pd.read_csv("buildings.csv",encoding="utf-8")

def toCharacter(name:str,sep=","):
    row = buildings[buildings.Name==name]
    row = row.replace(np.nan, '', regex=True) #将NaN替换为空字符串
    r = "" # result string
    r += row.Name.values[0]+sep
    r += "20"+sep # HousingSpace
    r += "1"+sep # UnlockTownHallLevel
    r += "1"+sep # UpgradeHouseLevel
    r += "0"+sep # Speed
    r += row.Hitpoints.values[0]+sep # Hitpoints
    r += "1800"+sep    # TrainingTime
    r += "500000"+sep   # TrainingCost
    r += "0"+sep    # UpgradeTimeH
    r += "0"+sep    # UpgradeCost

    min_attack_range = row.MinAttackRange
    attack_range = row.AttackRange
    if min_attack_range.values[0]=="": # 其实不需要特殊处理
        r += ""+sep    # MaxAttackRange
        r += row.AttackRange.values[0]+sep    # AttackRange
    else:
        r += ""+sep    # MaxAttackRange
        r += row.AttackRange.values[0]+sep    # AttackRange
        
    r += row.AttackRate.values[0]+sep   # AttackRate
    r += row.ReloadTime.values[0]+sep    # ReloadTime
    r += row.ShotsBeforeReload.values[0]+sep    # ShotsBeforeReload
    r += row.LaserDistance.values[0]+sep    # LaserDistance
    r += row.Damage.values[0]+sep    # Damage
    r += ""+sep    # LifeLeech
    r += row.AttackSpread.values[0]+sep    # AttackSpread
    r += ""+sep    # AttackDistanceOffsetPercent
    r += row.DamageOverFiveSeconds.values[0]+sep    # DamageOverFiveSeconds
    if row.DamageRadius.values[0] == "" and row.StunTimeMS.values[0] != "": # 支持单体震爆
        r += "10"+sep
    else:
        r += row.DamageRadius.values[0]+sep    # DamageRadius
    
    r += "TRUE"+sep    # FriendlyFire

    stun_time = row.StunTimeMS
    if stun_time.values[0]=="": #如果无震爆
        r += row.BoostTimeMs.values[0]+sep    # BoostTimeMs
        r += row.SpeedBoost.values[0]+sep    # SpeedBoost
        r += row.ArmorBoost.values[0]+sep    # ArmorBoost
        r += row.DamageBoost.values[0]+sep    # DamageBoost
    else: #如果有震爆
        r += row.StunTimeMS.values[0]+sep    # BoostTimeMs
        r += "-100"+sep    # SpeedBoost
        r += row.ArmorBoost.values[0]+sep    # ArmorBoost
        r += "-100"+sep    # DamageBoost
    
    r += "0"+sep    # Energy
    r += "TRUE"+sep    # IsNpc
    r += "TRUE"+sep    # CanAttackWhileWalking
    r += "TRUE"+sep    # TurnTowardsTarget
    r += "10"+sep    # XpGain
    r += row.TID.values[0]+sep    # TID
    r += row.InfoTID.values[0]+sep    # InfoTID
    r += row.SubtitleTID.values[0]+sep    # SubtitleTID
    r += row.SubtitleTID.values[0]+sep    # FlavorTID
    r += row.SWF.values[0]+sep    # SWF
    r += "TID_MODERATE"+sep    # SpeedTID
    r += "TID_MEDIUM"+sep    # AttackRangeTID
    r += row.SWF.values[0]+sep    # IconSWF
    r += row.ExportName.values[0]+sep    # IconExportName
    r += row.SWF.values[0]+sep    # BigPictureSWF
    r += row.ExportName.values[0]+sep    # BigPicture
    r += row.Projectile.values[0]+sep    # Projectile
    r += "Troop Deploy Assault Troop"+sep    # DeployEffect
    r += row.AttackEffect.values[0]+sep    # AttackEffect
    r += row.AttackEffect2.values[0]+sep    # AttackEffect2
    r += row.AttackEffect3.values[0]+sep    # AttackEffect3
    r += row.HitEffect.values[0]+sep    # HitEffect
    r += row.HitEffect2.values[0]+sep    # HitEffect2
    r += ""+sep    # DisembarkEffect
    r += "Tank Die"+sep    # DieEffect
    r += row.Name.values[0]+sep    # Animation
    if row.ExportNameNpc.values[0]=="":
        r += row.Name.values[0]+sep    # AnimationEnemy
    else:
        r += row.Name.values[0]+"_BG"+sep    # AnimationEnemy
    r += ""+sep    # MissEffect
    r += "Rifleman step"+sep    # Footstep
    r += "sfx/assault_unit_move_loop_01.wav"+sep    # MoveLoopSound
    r += ""+sep    # PatrolRadius
    r += ""+sep    # CombatSetupTimeMs
    r += ""+sep    # CombatTeardownTimeMs
    r += ""+sep    # CombatTeardownDelayMs
    r += ""+sep    # Flying
    r += ""+sep    # Hero

    return r

def getAnim(name:str):
    row = buildings[buildings.Name==name]
    row = row.replace(np.nan, '', regex=True) #将NaN替换为空字符串
    anim = f'"{row.Name.values[0]}",,,,,,,,,,\n'
    anim += ',"Name","HasDirections","VariationWeight","ActionFrame","TurningSpeed","GunTurningSpeed","TurnSmoothing","ExportName","SWF","Looping"\n'
    anim += ',"String","boolean","int","int","int","int","boolean","String","String","boolean"\n'
    anim += f',"walk","false",,,,,,"{row.ExportName.values[0]}","{row.SWF.values[0]}","true"\n'
    anim += f',"idle","false",,,,,,"{row.ExportName.values[0]}","{row.SWF.values[0]}","true"\n'
    anim += f',"attack","false",,,,,,"{row.ExportName.values[0]}","{row.SWF.values[0]}","false"\n'
    anim += f',"celebrate","false",,,,,,"{row.ExportName.values[0]}","{row.SWF.values[0]}","true"\n'
    anim += f',"die","false",,,,,,"{row.ExportNameDamaged.values[0]}","sc/in-game.sc","false"\n'
    if row.ExportNameNpc.values[0]=="":
        return anim
    else:
        anim = f'"{row.Name.values[0]}_BG",,,,,,,,,,\n'
        anim += ',"Name","HasDirections","VariationWeight","ActionFrame","TurningSpeed","GunTurningSpeed","TurnSmoothing","ExportName","SWF","Looping"\n'
        anim += ',"String","boolean","int","int","int","int","boolean","String","String","boolean"\n'
        anim += f',"walk","false",,,,,,"{row.ExportNameNpc.values[0]}","{row.SWF.values[0]}","true"\n'
        anim += f',"idle","false",,,,,,"{row.ExportNameNpc.values[0]}","{row.SWF.values[0]}","true"\n'
        anim += f',"attack","false",,,,,,"{row.ExportNameNpc.values[0]}","{row.SWF.values[0]}","false"\n'
        anim += f',"celebrate","false",,,,,,"{row.ExportNameNpc.values[0]}","{row.SWF.values[0]}","true"\n'
        anim += f',"die","false",,,,,,"{row.ExportNameDamaged.values[0]}","sc/in-game.sc","false"\n'

def getSpell(name:str):
    row = buildings[buildings.Name==name]
    row = row.replace(np.nan, '', regex=True) #将NaN替换为空字符串
    text = f'{row.Name.values[0]},TRUE,999,1,0,0,0,78,8000000,0,0,,,,,,1,300,1,FALSE,,,,,TRUE,0,1,{row.Name.values[0]},1,,88,{row.TID.values[0]},{row.InfoTID.values[0]},{row.SubtitleTID.values[0]},{row.SWF.values[0]},{row.ExportName.values[0]},{row.SWF.values[0]},{row.ExportName.values[0]},Weapon Deploy,,,,,,,,'
    return text



print("提示: 按[CTRL]+[C]退出。")
while(1):
    building_name = input("输入你要转换为部队的建筑名称ID")
    print("===把下一行复制到characters.csv===")
    print(toCharacter(building_name))
    print("===把下一行复制到animations.csv===")
    print(getAnim(building_name))
    print("===把下一行复制到spells.csv===")
    print(getSpell(building_name))
    

'''

print(getSpell("Harpoon3"))
print(getSpell("FlameSurprise3"))
print(getSpell("Scary Mortar"))
print(getSpell("IRSniper3"))
print(getSpell("BoomSurprise3"))
print(getSpell("Microwave Tower 3"))
print(getSpell("Bomb Tower 3"))
print(getSpell("Critter Launcher"))
print(getSpell("BoomSurprise3"))
print(getSpell("Boss Machine Gun"))
print(getSpell("Boss Mortar"))
#print(getAnim("Shock Launcher"))
#print(getSpell("Shock Launcher"))

'''


