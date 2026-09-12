import os,json

for walking in os.walk("."):
    file_list = walking[2]

for filename in file_list:
    with open(filename,"r",encoding="utf-8") as f:
        dic = json.load(f)
    print(f'{len(dic["home"]["resource_ships"])}\t{filename}')
